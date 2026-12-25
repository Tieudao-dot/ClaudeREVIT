using System;

namespace AIchatREVIT.Chat.Safety
{
    /// <summary>
    /// Cửa sổ chính của Revit mà mọi cửa sổ, hộp thoại của add-in thuộc về (lỗi dùng thử S5). Số cửa sổ do chính Revit đưa, lấy lúc cần lần
    /// đầu rồi giữ cho cả phiên. Không dùng <c>Process.MainWindowHandle</c>: hàm đó đoán, và lúc thẻ trước vừa đóng nó trả về cửa sổ bóng đổ
    /// tạm của Windows; bóng đổ mất thì Windows đóng luôn thẻ mới, lệnh thành "Không" dù khách chưa bấm.
    /// Chỉ dùng trên luồng giao diện.
    /// </summary>
    public sealed class OwnerWindow
    {
        private readonly Func<IntPtr> _read;
        private IntPtr _handle;

        public OwnerWindow(Func<IntPtr> read)
        {
            _read = read ?? throw new ArgumentNullException(nameof(read));
        }

        /// <summary>Số cửa sổ Revit; 0 khi Revit chưa cho biết (cửa sổ của add-in khi đó tự đứng giữa màn hình, trên cùng). Không ném lỗi.</summary>
        public IntPtr Handle
        {
            get
            {
                if (_handle == IntPtr.Zero)
                {
                    try
                    {
                        _handle = _read();
                    }
                    catch (Exception)
                    {
                        // Chưa đọc được: lần sau đọc lại.
                    }
                }

                return _handle;
            }
        }

        /// <summary>Không mở được cửa sổ thuộc cửa sổ đang giữ: bỏ đi, lần sau hỏi lại Revit.</summary>
        public void Forget() => _handle = IntPtr.Zero;
    }
}
