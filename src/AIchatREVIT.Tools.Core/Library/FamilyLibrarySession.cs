using System;
using System.Collections.Generic;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M5: bộ nhớ của phiên cho thư viện family.
    /// <list type="bullet">
    /// <item>Các file <c>find_library_families</c> đã trả Claude (tên thư viện + đường dẫn tương đối): <c>load_family</c> chỉ nạp
    /// file có ở đây, nên Claude không tự bịa được đường dẫn nào khác trong thư viện. Nhớ tối đa
    /// <see cref="ToolLimits.MaxRememberedLibraryResults"/> mục (bỏ mục cũ nhất).</item>
    /// <item>Số lần nạp family trong lượt chat (<see cref="ToolLimits.MaxFamilyLoadsPerTurn"/>). <see cref="NewChatMessage"/> đặt về 0;
    /// add-in gọi khi khách bấm Gửi (nối ở bước gộp: <c>SafetyServices.Guard</c>). Chưa nối thì mọi lần nạp trong phiên Revit tính
    /// chung (chặt hơn, không lỏng hơn).</item>
    /// </list>
    /// Gọi được từ luồng bất kỳ.
    /// </summary>
    public sealed class FamilyLibrarySession
    {
        private readonly object _sync = new object();
        private readonly HashSet<string> _found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<string> _order = new Queue<string>();
        private int _loadsInTurn;

        /// <summary>Bộ dùng chung của phiên Revit (Revit thật).</summary>
        public static FamilyLibrarySession Shared { get; } = new FamilyLibrarySession();

        /// <summary>Số lần nạp family thành công trong lượt chat hiện tại.</summary>
        public int LoadsInTurn
        {
            get
            {
                lock (_sync)
                {
                    return _loadsInTurn;
                }
            }
        }

        /// <summary>Lượt chat mới: số lần nạp về 0 (kết quả tìm vẫn nhớ).</summary>
        public void NewChatMessage()
        {
            lock (_sync)
            {
                _loadsInTurn = 0;
            }
        }

        /// <summary>Nhớ một file đã trả Claude.</summary>
        public void Remember(string library, string relativePath)
        {
            string key = Key(library, relativePath);
            lock (_sync)
            {
                if (!_found.Add(key))
                {
                    return;
                }

                _order.Enqueue(key);
                while (_order.Count > ToolLimits.MaxRememberedLibraryResults)
                {
                    _found.Remove(_order.Dequeue());
                }
            }
        }

        /// <summary>File này đã có trong kết quả tìm trả Claude.</summary>
        public bool WasFound(string library, string relativePath)
        {
            string key = Key(library, relativePath);
            lock (_sync)
            {
                return _found.Contains(key);
            }
        }

        /// <summary>Còn được nạp trong lượt này không; được thì giữ chỗ (đếm luôn). Nạp lỗi thì gọi <see cref="ReleaseLoad"/>.</summary>
        public bool TryReserveLoad()
        {
            lock (_sync)
            {
                if (_loadsInTurn >= ToolLimits.MaxFamilyLoadsPerTurn)
                {
                    return false;
                }

                _loadsInTurn++;
                return true;
            }
        }

        /// <summary>Trả chỗ đã giữ khi lần nạp không thành (bị từ chối, khách bấm Không, Revit lỗi).</summary>
        public void ReleaseLoad()
        {
            lock (_sync)
            {
                if (_loadsInTurn > 0)
                {
                    _loadsInTurn--;
                }
            }
        }

        /// <summary>Khoá so sánh: tên thư viện và đường dẫn tương đối, dấu phân cách thống nhất, không phân biệt hoa thường (như Windows).</summary>
        internal static string Key(string library, string relativePath) =>
            (library ?? string.Empty).Trim() + "\n" + LibraryIndex.NormalizeRelative(relativePath);
    }
}
