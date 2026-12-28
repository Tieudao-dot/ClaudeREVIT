using System;

namespace AIchatREVIT.Chat.Theming
{
    /// <summary>
    /// Bộ màu đang dùng cho cả add-in. Add-in đặt lại khi Revit báo đổi giao diện; khung chat, cửa sổ và biểu tượng
    /// ribbon nghe sự kiện <see cref="Changed"/> và phải gỡ đăng ký khi đóng (xem <see cref="Subscribe"/>).
    /// </summary>
    public sealed class ThemeState
    {
        private readonly object _gate = new object();
        private EventHandler<ThemeKind>? _changed;
        private ThemeKind _current;
        private int _fontScalePercent = ChatFontScale.DefaultPercent;

        public ThemeState(ThemeKind initial = ThemeKind.Light)
        {
            _current = initial;
        }

        public ThemeKind Current
        {
            get
            {
                lock (_gate)
                {
                    return _current;
                }
            }
        }

        /// <summary>Mức cỡ chữ đang dùng, phần trăm (đợt UX 2, U14; một trong <see cref="ChatFontScale.Levels"/>).</summary>
        public int FontScalePercent
        {
            get
            {
                lock (_gate)
                {
                    return _fontScalePercent;
                }
            }
        }

        /// <summary>
        /// Đặt mức cỡ chữ (về mức gần nhất của <see cref="ChatFontScale.Levels"/>); trả true nếu có đổi. Báo qua <see cref="Changed"/> với
        /// bộ màu hiện tại (người nghe dựng lại tài nguyên theo <see cref="FontScalePercent"/>).
        /// </summary>
        public bool SetFontScale(int percent)
        {
            EventHandler<ThemeKind>? handler;
            ThemeKind kind;
            lock (_gate)
            {
                int next = ChatFontScale.Normalize(percent);
                if (_fontScalePercent == next)
                {
                    return false;
                }

                _fontScalePercent = next;
                handler = _changed;
                kind = _current;
            }

            handler?.Invoke(this, kind);
            return true;
        }

        /// <summary>Báo khi bộ màu đổi thật (đặt lại cùng bộ màu thì không báo).</summary>
        public event EventHandler<ThemeKind>? Changed
        {
            add
            {
                lock (_gate)
                {
                    _changed += value;
                }
            }

            remove
            {
                lock (_gate)
                {
                    _changed -= value;
                }
            }
        }

        /// <summary>Số nơi đang nghe sự kiện (để test kiểm không rò đăng ký).</summary>
        internal int SubscriberCount
        {
            get
            {
                lock (_gate)
                {
                    return _changed?.GetInvocationList().Length ?? 0;
                }
            }
        }

        /// <summary>Đặt bộ màu; trả true nếu có đổi.</summary>
        public bool Set(ThemeKind kind)
        {
            EventHandler<ThemeKind>? handler;
            lock (_gate)
            {
                if (_current == kind)
                {
                    return false;
                }

                _current = kind;
                handler = _changed;
            }

            handler?.Invoke(this, kind);
            return true;
        }

        /// <summary>Đăng ký nghe đổi bộ màu; Dispose kết quả để gỡ (gọi nhiều lần cũng an toàn).</summary>
        public IDisposable Subscribe(Action<ThemeKind> onChanged)
        {
            if (onChanged == null)
            {
                throw new ArgumentNullException(nameof(onChanged));
            }

            EventHandler<ThemeKind> handler = (_, kind) => onChanged(kind);
            Changed += handler;
            return new Subscription(this, handler);
        }

        private sealed class Subscription : IDisposable
        {
            private ThemeState? _owner;
            private readonly EventHandler<ThemeKind> _handler;

            public Subscription(ThemeState owner, EventHandler<ThemeKind> handler)
            {
                _owner = owner;
                _handler = handler;
            }

            public void Dispose()
            {
                ThemeState? owner = System.Threading.Interlocked.Exchange(ref _owner, null);
                if (owner != null)
                {
                    owner.Changed -= _handler;
                }
            }
        }
    }
}
