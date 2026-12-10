using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Một nhóm lệnh (đợt nâng cấp N0, 09/12/2026). Mỗi đợt thêm lệnh khai báo nhóm của mình ở một file riêng
    /// (<c>Tools.Core/Groups/&lt;Nhóm&gt;Tools.cs</c>) rồi đăng ký bằng đúng một dòng ở chỗ giữ sẵn trong <see cref="ToolGroups"/>.
    /// Danh mục lệnh (<see cref="ToolCatalog"/>), danh sách tên (<see cref="ToolNames.All"/>) và tên tiếng Việt
    /// (<see cref="ToolNames.DisplayNames"/>) đều tính từ các nhóm đã đăng ký, nên không đợt nào phải sửa các file đó.
    /// Cách thêm nhóm: <c>docs/nang-cap/cho-cam.md</c>.
    /// </summary>
    public interface IToolGroup
    {
        /// <summary>Tên nhóm (chỉ để báo lỗi và kiểm thử), vd <c>core</c>, <c>nc1-transform</c>.</summary>
        string Name { get; }

        /// <summary>Lệnh của nhóm, đúng thứ tự hiện trong <c>tools/list</c>.</summary>
        IReadOnlyList<ToolEntry> Tools { get; }
    }

    /// <summary>
    /// Một lệnh trong nhóm: tên lệnh (Claude thấy <c>mcp__aichatrevit__&lt;tên&gt;</c>), tên tiếng Việt hiện ở dòng trạng thái
    /// khung chat, và hàm dựng <see cref="ToolSpec"/>. Tên và tên tiếng Việt đọc được mà không phải dựng lệnh.
    /// </summary>
    public sealed class ToolEntry
    {
        public ToolEntry(string name, string displayName, Func<ToolSpec> create)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Thiếu tên lệnh.", nameof(name));
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                throw new ArgumentException("Lệnh " + name + " thiếu tên tiếng Việt.", nameof(displayName));
            }

            Name = name;
            DisplayName = displayName;
            Create = create ?? throw new ArgumentNullException(nameof(create));
        }

        public string Name { get; }

        /// <summary>Tên tiếng Việt cho khách (dòng trạng thái "Claude đang dùng lệnh …", tiêu đề lệnh trong <c>tools/list</c>).</summary>
        public string DisplayName { get; }

        /// <summary>Dựng lệnh. Gọi mỗi lần dựng danh mục; không đụng Revit.</summary>
        public Func<ToolSpec> Create { get; }
    }

    /// <summary>Nhóm lệnh dựng sẵn từ danh sách <see cref="ToolEntry"/> (đủ cho mọi nhóm; không cần tự viết lớp nhóm).</summary>
    public sealed class ToolGroup : IToolGroup
    {
        public ToolGroup(string name, params ToolEntry[] tools)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Thiếu tên nhóm.", nameof(name));
            }

            Name = name;
            Tools = (tools ?? throw new ArgumentNullException(nameof(tools))).ToList();
        }

        public string Name { get; }

        public IReadOnlyList<ToolEntry> Tools { get; }
    }
}
