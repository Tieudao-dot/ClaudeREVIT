using System;
using System.Collections.Generic;

namespace AIchatREVIT.Skills.Markdown
{
    /// <summary>
    /// Mô hình Markdown tối giản dùng để chuyển skill sang Word / PDF và ngược lại. Giữ đúng các thành phần kế hoạch ghi
    /// (09/12/2026): tiêu đề, đoạn văn, danh sách chấm, danh sách số, chữ đậm, chữ nghiêng, mã trong dòng, khối mã, bảng đơn
    /// giản. Mọi thứ khác (trích dẫn, đường kẻ, liên kết…) giữ nguyên chữ trong một đoạn văn.
    /// </summary>
    public abstract class MdBlock
    {
    }

    public sealed class MdHeading : MdBlock
    {
        public MdHeading(int level, IReadOnlyList<MdRun> runs)
        {
            Level = Math.Max(1, Math.Min(6, level));
            Runs = runs;
        }

        public int Level { get; }

        public IReadOnlyList<MdRun> Runs { get; }
    }

    /// <summary>Đoạn văn; xuống dòng trong đoạn là run có chữ "\n".</summary>
    public sealed class MdParagraph : MdBlock
    {
        public MdParagraph(IReadOnlyList<MdRun> runs)
        {
            Runs = runs;
        }

        public IReadOnlyList<MdRun> Runs { get; }
    }

    /// <summary>Một mục danh sách. Các mục liền nhau cùng loại tạo thành một danh sách.</summary>
    public sealed class MdListItem : MdBlock
    {
        public MdListItem(bool ordered, int level, int number, IReadOnlyList<MdRun> runs)
        {
            Ordered = ordered;
            Level = Math.Max(0, Math.Min(MaxLevel, level));
            Number = number;
            Runs = runs;
        }

        public const int MaxLevel = 8;

        public bool Ordered { get; }

        /// <summary>Cấp lồng, từ 0.</summary>
        public int Level { get; }

        /// <summary>Số thứ tự (danh sách số).</summary>
        public int Number { get; }

        public IReadOnlyList<MdRun> Runs { get; }
    }

    /// <summary>Khối mã: các dòng giữ nguyên, kể cả dòng rào <c>```</c>.</summary>
    public sealed class MdCodeBlock : MdBlock
    {
        public MdCodeBlock(IReadOnlyList<string> lines)
        {
            Lines = lines;
        }

        /// <summary>Mọi dòng của khối, gồm dòng mở <c>```ngôn-ngữ</c> và dòng đóng <c>```</c>.</summary>
        public IReadOnlyList<string> Lines { get; }
    }

    /// <summary>Phần đầu YAML của SKILL.md (các dòng giữa hai dòng <c>---</c>, gồm cả hai dòng đó).</summary>
    public sealed class MdFrontmatter : MdBlock
    {
        public MdFrontmatter(IReadOnlyList<string> lines)
        {
            Lines = lines;
        }

        public IReadOnlyList<string> Lines { get; }
    }

    /// <summary>Bảng đơn giản: hàng đầu là tiêu đề; mỗi ô là một dòng chữ có định dạng trong dòng.</summary>
    public sealed class MdTable : MdBlock
    {
        public MdTable(IReadOnlyList<IReadOnlyList<IReadOnlyList<MdRun>>> rows)
        {
            Rows = rows;
        }

        public IReadOnlyList<IReadOnlyList<IReadOnlyList<MdRun>>> Rows { get; }
    }

    /// <summary>Một đoạn chữ cùng định dạng.</summary>
    public sealed class MdRun
    {
        public MdRun(string text, bool bold = false, bool italic = false, bool code = false)
        {
            Text = text ?? string.Empty;
            Bold = bold;
            Italic = italic;
            Code = code;
        }

        public string Text { get; }

        public bool Bold { get; }

        public bool Italic { get; }

        public bool Code { get; }

        public bool SameStyle(MdRun other) => Bold == other.Bold && Italic == other.Italic && Code == other.Code;

        public MdRun WithText(string text) => new MdRun(text, Bold, Italic, Code);
    }
}
