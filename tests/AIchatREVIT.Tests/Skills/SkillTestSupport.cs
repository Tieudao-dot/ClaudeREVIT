using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using AIchatREVIT.Skills;

namespace AIchatREVIT.Tests.Skills
{
    /// <summary>
    /// Thư mục tạm riêng cho từng test (tên ngẫu nhiên, không dùng đường dẫn cố định dùng chung), giả lập ba chỗ của Skill vẽ:
    /// thư mục add-in (Default), %AppData%\AIchatREVIT, %LocalAppData%\AIchatREVIT. Xoá khi test xong.
    /// </summary>
    internal sealed class SkillSandbox : IDisposable
    {
        public SkillSandbox(bool withDefault = true)
        {
            Root = Path.Combine(Path.GetTempPath(), "aichatrevit-skill-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            AddinDirectory = Path.Combine(Root, "addin", "AIchatREVIT");
            DefaultDirectory = Path.Combine(AddinDirectory, SkillLocations.DefaultFolderName);
            Roaming = Path.Combine(Root, "roaming", "AIchatREVIT");
            Local = Path.Combine(Root, "local", "AIchatREVIT");
            if (withDefault)
            {
                Directory.CreateDirectory(DefaultDirectory);
            }

            Locations = new SkillLocations(withDefault ? DefaultDirectory : null, Roaming, Local);
            Store = new SkillFileStore(Locations);
        }

        public string Root { get; }

        public string AddinDirectory { get; }

        public string DefaultDirectory { get; }

        public string Roaming { get; }

        public string Local { get; }

        public SkillLocations Locations { get; }

        public SkillFileStore Store { get; }

        public SkillLibrary Library(IAdminSkillSource? admin = null)
        {
            var library = new SkillLibrary(Store, admin ?? NoAdminSkills.Instance);
            library.Reload();
            return library;
        }

        public void AddDefault(string name, string description, string body) =>
            WriteSkill(DefaultDirectory, name, new SkillDocument(name, description, body).ToMarkdown());

        public static void WriteSkill(string folder, string name, string markdown)
        {
            string dir = Path.Combine(folder, name);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, SkillLocations.SkillFileName), markdown, new UTF8Encoding(false));
        }

        /// <summary>Mã băm của mọi file (đường dẫn tương đối + nội dung) trong một thư mục: để chứng minh thư mục không đổi.</summary>
        public static string Snapshot(string folder)
        {
            if (!Directory.Exists(folder))
            {
                return "(không có)";
            }

            var builder = new StringBuilder();
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
            {
                using (SHA256 sha = SHA256.Create())
                {
                    builder.Append(file.Substring(folder.Length)).Append('=')
                        .Append(BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(file)))).Append('\n');
                }
            }

            return builder.ToString();
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Root, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>Nguồn Admin giả cho test (bản chạy thật dùng <see cref="NoAdminSkills"/> tới phần D).</summary>
    internal sealed class FakeAdminSource : IAdminSkillSource
    {
        public List<SkillDocument> Skills { get; } = new List<SkillDocument>();

        public IReadOnlyList<SkillDocument> Load() => Skills.ToList();
    }

    /// <summary>Dựng file .zip / .docx ngay trong test (không commit file nhị phân).</summary>
    internal static class TestZip
    {
        public static byte[] Build(params (string Name, byte[] Data)[] entries)
        {
            using (var stream = new MemoryStream())
            {
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                {
                    foreach ((string name, byte[] data) in entries)
                    {
                        ZipArchiveEntry entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                        using (Stream s = entry.Open())
                        {
                            s.Write(data, 0, data.Length);
                        }
                    }
                }

                return stream.ToArray();
            }
        }

        public static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);
    }

    /// <summary>Dựng .docx kiểu Word thật (chạy chữ bị cắt, siêu liên kết, sdt, numPr, mã kiểu đề mục…) bằng XML viết tay.</summary>
    internal static class WordLikeDocx
    {
        public const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

        private const string ContentTypes =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
            + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
            + "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
            + "<Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/>"
            + "</Types>";

        private const string RootRels =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
            + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/>"
            + "</Relationships>";

        private const string DocumentRels =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
            + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>"
            + "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/numbering\" Target=\"numbering.xml\"/>"
            + "<Relationship Id=\"rId9\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink\" Target=\"https://example.invalid/\" TargetMode=\"External\"/>"
            + "</Relationships>";

        /// <summary>Kiểu của Word bản tiếng Việt: mã kiểu "u1" là đề mục 1 (tên "heading 1"), kiểu mã nguồn dùng phông Consolas.</summary>
        public const string Styles =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<w:styles xmlns:w=\"" + W + "\">"
            + "<w:style w:type=\"paragraph\" w:default=\"1\" w:styleId=\"Normal\"><w:name w:val=\"Normal\"/></w:style>"
            + "<w:style w:type=\"paragraph\" w:styleId=\"u1\"><w:name w:val=\"heading 1\"/><w:basedOn w:val=\"Normal\"/><w:pPr><w:outlineLvl w:val=\"0\"/></w:pPr></w:style>"
            + "<w:style w:type=\"paragraph\" w:styleId=\"u2\"><w:name w:val=\"heading 2\"/><w:basedOn w:val=\"Normal\"/></w:style>"
            + "<w:style w:type=\"paragraph\" w:styleId=\"Danhsach\"><w:name w:val=\"List Paragraph\"/><w:basedOn w:val=\"Normal\"/></w:style>"
            + "<w:style w:type=\"paragraph\" w:styleId=\"MaNguon\"><w:name w:val=\"Ma nguon\"/><w:rPr><w:rFonts w:ascii=\"Consolas\" w:hAnsi=\"Consolas\"/></w:rPr></w:style>"
            + "<w:style w:type=\"character\" w:styleId=\"Manh\"><w:name w:val=\"Strong\"/><w:rPr><w:b/></w:rPr></w:style>"
            + "</w:styles>";

        public const string Numbering =
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
            + "<w:numbering xmlns:w=\"" + W + "\">"
            + "<w:abstractNum w:abstractNumId=\"10\"><w:lvl w:ilvl=\"0\"><w:start w:val=\"1\"/><w:numFmt w:val=\"bullet\"/></w:lvl><w:lvl w:ilvl=\"1\"><w:start w:val=\"1\"/><w:numFmt w:val=\"bullet\"/></w:lvl></w:abstractNum>"
            + "<w:abstractNum w:abstractNumId=\"20\"><w:lvl w:ilvl=\"0\"><w:start w:val=\"1\"/><w:numFmt w:val=\"decimal\"/></w:lvl></w:abstractNum>"
            + "<w:num w:numId=\"5\"><w:abstractNumId w:val=\"10\"/></w:num>"
            + "<w:num w:numId=\"6\"><w:abstractNumId w:val=\"20\"/></w:num>"
            + "</w:numbering>";

        public static byte[] Build(string bodyXml, string? styles = Styles, string? numbering = Numbering, params (string Name, byte[] Data)[] extra)
        {
            string document = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
                + "<w:document xmlns:w=\"" + W + "\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\""
                + " xmlns:mc=\"http://schemas.openxmlformats.org/markup-compatibility/2006\"><w:body>" + bodyXml + "<w:sectPr/></w:body></w:document>";
            var entries = new List<(string, byte[])>
            {
                ("[Content_Types].xml", TestZip.Utf8(ContentTypes)),
                ("_rels/.rels", TestZip.Utf8(RootRels)),
                ("word/_rels/document.xml.rels", TestZip.Utf8(DocumentRels)),
                ("word/document.xml", TestZip.Utf8(document)),
            };
            if (styles != null)
            {
                entries.Add(("word/styles.xml", TestZip.Utf8(styles)));
            }

            if (numbering != null)
            {
                entries.Add(("word/numbering.xml", TestZip.Utf8(numbering)));
            }

            entries.AddRange(extra);
            return TestZip.Build(entries.ToArray());
        }

        public static string P(string style, string runs) =>
            "<w:p><w:pPr><w:pStyle w:val=\"" + style + "\"/></w:pPr>" + runs + "</w:p>";

        public static string R(string text, string rPr = "") =>
            "<w:r>" + (rPr.Length > 0 ? "<w:rPr>" + rPr + "</w:rPr>" : string.Empty) + "<w:t xml:space=\"preserve\">" + text + "</w:t></w:r>";

        public static string Li(int numId, int level, string runs) =>
            "<w:p><w:pPr><w:pStyle w:val=\"Danhsach\"/><w:numPr><w:ilvl w:val=\"" + level + "\"/><w:numId w:val=\"" + numId + "\"/></w:numPr></w:pPr>" + runs + "</w:p>";
    }
}
