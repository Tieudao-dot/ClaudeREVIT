using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using AIchatREVIT.Chat.History;
using AIchatREVIT.Chat.Projects;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>Thư mục tạm riêng cho từng test: dữ liệu add-in, thư mục dự án của "khách" và một thư mục bên ngoài.</summary>
    internal sealed class ProjectSandbox : IDisposable
    {
        public static readonly TimeSpan Wait = TimeSpan.FromSeconds(30);

        public ProjectSandbox()
        {
            Root = Path.Combine(Path.GetTempPath(), "aichatrevit-project-test-" + Guid.NewGuid().ToString("N"));
            Folder = Path.Combine(Root, "du-an");
            Outside = Path.Combine(Root, "ngoai");
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(Outside);
            Locations = new ProjectLocations(Path.Combine(Root, "roaming"));
            Store = new ProjectStore(Locations, Wait);
            Rules = new ProjectRuleStore(Store);
        }

        public string Root { get; }

        public string Folder { get; }

        public string Outside { get; }

        public ProjectLocations Locations { get; }

        public ProjectStore Store { get; }

        public ProjectRuleStore Rules { get; }

        public string Write(string relative, string text) => WriteBytes(relative, new UTF8Encoding(false).GetBytes(text));

        public string WriteBytes(string relative, byte[] bytes, string? root = null)
        {
            string path = Path.Combine(root ?? Folder, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        /// <summary>Thư mục mới trong sandbox (mỗi dự án một thư mục).</summary>
        public string NewFolder(string name)
        {
            string path = Path.Combine(Root, "f-" + name);
            Directory.CreateDirectory(path);
            return path;
        }

        public ProjectListing Scan() => ProjectScanner.Scan(Folder, false, Wait, CancellationToken.None);

        public DocumentContent Read(ProjectListing listing, int number) => new ProjectDocumentReader().Read(listing, number, Wait, CancellationToken.None);

        /// <summary>Ghi một file rồi đọc lại qua đúng đường liệt kê → số thứ tự.</summary>
        public DocumentContent ReadFile(string name, byte[] bytes)
        {
            WriteBytes(name, bytes);
            ProjectListing listing = Scan();
            foreach (ProjectFile file in listing.Files)
            {
                if (file.DisplayPath == name)
                {
                    return Read(listing, file.Number);
                }
            }

            throw new InvalidOperationException("Không thấy " + name);
        }

        public static ProjectIdentity Identity(string? path, string? creation = null, string key = "doc") =>
            ProjectIdentity.From(new DocumentFacts { RuntimeKey = key, Title = "t", PathName = path, CreationGuid = creation });

        public void Dispose()
        {
            try
            {
                Directory.Delete(Root, true);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Thư mục tạm: để lại cũng được.
            }
        }

        public static byte[] Zip(params (string Name, string Text)[] entries)
        {
            using (var memory = new MemoryStream())
            {
                using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
                {
                    foreach ((string name, string text) in entries)
                    {
                        using (var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false)))
                        {
                            writer.Write(text);
                        }
                    }
                }

                return memory.ToArray();
            }
        }

        private const string W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        private const string S = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        public static byte[] Docx(string body, params (string Type, string Name, string Inner)[] parts)
        {
            var entries = new List<(string, string)> { ("word/document.xml", "<w:document xmlns:w=\"" + W + "\"><w:body>" + body + "</w:body></w:document>") };
            var rels = new StringBuilder("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
            for (int i = 0; i < parts.Length; i++)
            {
                (string type, string name, string inner) = parts[i];
                string root = type == "header" ? "hdr" : type == "footer" ? "ftr" : type;
                rels.Append("<Relationship Id=\"r" + i + "\" Type=\"" + R + "/" + type + "\" Target=\"" + name + "\"/>");
                entries.Add(("word/" + name, "<w:" + root + " xmlns:w=\"" + W + "\">" + inner + "</w:" + root + ">"));
            }

            entries.Add(("word/_rels/document.xml.rels", rels.Append("</Relationships>").ToString()));
            return Zip(entries.ToArray());
        }

        public static string Paragraph(string text) => "<w:p><w:r><w:t>" + text + "</w:t></w:r></w:p>";

        /// <summary>File Excel tối giản: mỗi trang là tên và XML phần trong &lt;sheetData&gt;.</summary>
        public static byte[] Xlsx(params (string Name, string Rows)[] sheets) => Xlsx(null, sheets);

        public static byte[] Xlsx(string? sharedString, params (string Name, string Rows)[] sheets)
        {
            var book = new StringBuilder("<workbook xmlns=\"" + S + "\" xmlns:r=\"" + R + "\"><sheets>");
            var rels = new StringBuilder("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
            var entries = new List<(string, string)>();
            for (int i = 0; i < sheets.Length; i++)
            {
                int n = i + 1;
                book.Append("<sheet name=\"" + sheets[i].Name + "\" sheetId=\"" + n + "\" r:id=\"rId" + n + "\"/>");
                rels.Append("<Relationship Id=\"rId" + n + "\" Type=\"" + R + "/worksheet\" Target=\"worksheets/sheet" + n + ".xml\"/>");
                entries.Add(("xl/worksheets/sheet" + n + ".xml", "<worksheet xmlns=\"" + S + "\"><sheetData>" + sheets[i].Rows + "</sheetData></worksheet>"));
            }

            if (sharedString != null)
            {
                entries.Add(("xl/sharedStrings.xml", "<sst xmlns=\"" + S + "\"><si><t>" + sharedString + "</t></si></sst>"));
            }

            entries.Add(("xl/workbook.xml", book.Append("</sheets></workbook>").ToString()));
            entries.Add(("xl/_rels/workbook.xml.rels", rels.Append("</Relationships>").ToString()));
            return Zip(entries.ToArray());
        }

        public static string Cell(string reference, string text) => "<c r=\"" + reference + "\" t=\"inlineStr\"><is><t>" + text + "</t></is></c>";

        /// <summary>Lối tắt thư mục: junction trên Windows (không cần quyền quản trị), symlink nơi khác.</summary>
        public static void LinkDirectory(string link, string target)
        {
            if (Path.DirectorySeparatorChar == '\\')
            {
                Mklink("/J", link, target);
                return;
            }

#if NET
            Directory.CreateSymbolicLink(link, target);
#endif
        }

        /// <summary>Gỡ lối tắt thư mục (kể cả lối tắt gãy), không đụng đích.</summary>
        public static void Unlink(string link)
        {
            if (Path.DirectorySeparatorChar == '\\')
            {
                Directory.Delete(link);
            }
            else
            {
                File.Delete(link);
            }
        }

        /// <summary>Lối tắt file; Windows không cho (không có quyền) thì false.</summary>
        public static bool TryLinkFile(string link, string target)
        {
            try
            {
#if NET
                File.CreateSymbolicLink(link, target);
                return true;
#else
                return Mklink(string.Empty, link, target);
#endif
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static bool Mklink(string flag, string link, string target)
        {
            var start = new ProcessStartInfo("cmd.exe", "/c mklink " + flag + " \"" + link + "\" \"" + target + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using (Process process = Process.Start(start)!)
            {
                process.WaitForExit();
                return process.ExitCode == 0;
            }
        }
    }
}
