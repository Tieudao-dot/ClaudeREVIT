using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M5: tìm family trong thư viện Revit trên máy (<c>find_library_families</c>, chỉ đọc) và nạp một family
    /// đã tìm thấy vào dự án (<c>load_family</c>, ghi). Đăng ký ở ToolGroups.cs (// m5) cùng nhóm "m5-family" với
    /// <see cref="HostedFamilyTools"/>.
    /// <para>
    /// An toàn: chỉ thư mục thư viện Revit khai trên máy (không đường mạng, không qua lối tắt), chỉ file <c>.rfa</c> đã trả trong kết
    /// quả tìm (<see cref="FamilyLibrarySession"/>), kiểm lại đường dẫn bằng <see cref="SafePaths"/> ngay trước khi nạp, không quá
    /// <see cref="ToolLimits.MaxFamilyFileMb"/> MB, không mới hơn đời Revit đang chạy, không nạp đè family cùng tên đã có, tối đa
    /// <see cref="ToolLimits.MaxFamilyLoadsPerTurn"/> lần mỗi lượt. Nạp là một bước Ctrl+Z "AIchatREVIT: load_family". Mô tả gửi
    /// Claude viết gọn vì ngân sách <c>tools/list</c> của M5 là 3 600 ký tự cho ba lệnh.
    /// </para>
    /// </summary>
    internal static class LibraryFamilyTools
    {
        public const string FindLibraryFamilies = "find_library_families";

        public const string LoadFamily = "load_family";

        public static readonly ToolEntry FindEntry = new ToolEntry(FindLibraryFamilies, "Tìm family trong thư viện", Find);

        public static readonly ToolEntry LoadEntry = new ToolEntry(LoadFamily, "Nạp family", Load);

        private const long BytesPerKb = 1024;

        private static ToolSpec Find()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("name_contains", Schema.Name("Part of the file name."))
                .Optional("folder_contains", Schema.Name("Part of the folder path."))
                .Optional("limit", new NumberSchema("Page size.", 1, ToolLimits.MaxLibraryResults, integer: true))
                .Optional("offset", new NumberSchema("Skip.", 0, int.MaxValue / 2, integer: true));

            return new ToolSpec(
                FindLibraryFamilies,
                "Search the Revit family libraries on this computer (Revit Places; local folders only) for .rfa files. Use a result with load_family.",
                schema,
                writes: false,
                destructive: false,
                prepare: args =>
                {
                    string name = Args.Str(args, "name_contains")!;
                    string? folder = Args.Str(args, "folder_contains");
                    int limit = Args.Int(args, "limit", ToolLimits.MaxLibraryResults);
                    int offset = Args.Int(args, "offset", 0);
                    return context =>
                    {
                        IReadOnlyList<LibraryRoot> roots = context.Backend.GetLibraryRoots();
                        if (roots.Count == 0)
                        {
                            return JsonValue.NewObject().Add("total", 0).Add("families", JsonValue.NewArray()).Add("hint", LibraryErrors.NoLibraries);
                        }

                        LibrarySearch search = LibraryIndex.Search(roots, name, folder);
                        int running = RunningVersion(context);
                        JsonValue items = JsonValue.NewArray();
                        foreach (LibraryHit hit in search.Hits.Skip(offset).Take(limit))
                        {
                            context.Backend.FamilyLibrary.Remember(hit.Library, hit.RelativePath);
                            FamilyFileVersion version = context.Backend.ReadFamilyFileVersion(hit.FullPath);
                            string? problem = FileProblem(hit.SizeBytes, version, running);
                            JsonValue item = JsonValue.NewObject()
                                .Add("library", hit.Library)
                                .Add("rfa", hit.RelativePath)
                                .Add("size_kb", (hit.SizeBytes + BytesPerKb - 1) / BytesPerKb)
                                .Add("revit", version.Format ?? "unknown")
                                .Add("loadable", problem == null);
                            if (problem != null)
                            {
                                item.Add("why_not", problem);
                            }

                            if (hit.HasTypeCatalog)
                            {
                                item.Add("type_catalog", true);
                            }

                            items.Append(item);
                        }

                        JsonValue result = JsonValue.NewObject()
                            .Add("total", search.Hits.Count)
                            .Add("offset", offset)
                            .Add("families", items)
                            .Add("files_scanned", search.Scanned);
                        int shownEnd = Math.Min(search.Hits.Count, offset) + items.Count;
                        if (shownEnd < search.Hits.Count)
                        {
                            result.Add("note", Count(search.Hits.Count - shownEnd) + " more results. Call again with offset=" + Count(shownEnd)
                                + ", or narrow name_contains / folder_contains.");
                        }
                        else if (offset > 0 && offset >= search.Hits.Count && search.Hits.Count > 0)
                        {
                            result.Add("note", "offset=" + Count(offset) + " is past the end: there are only " + Count(search.Hits.Count) + " results.");
                        }

                        if (search.StoppedEarly)
                        {
                            result.Add("incomplete", "Stopped after " + Count(ToolLimits.MaxLibraryFilesScanned)
                                + " files: the search did not finish. Narrow it with folder_contains.");
                        }
                        else if (search.TooDeep)
                        {
                            result.Add("incomplete", "Folders deeper than " + Count(ToolLimits.MaxLibrarySearchDepth) + " levels were not searched.");
                        }

                        if (search.Skipped.Count > 0)
                        {
                            JsonValue skipped = JsonValue.NewArray();
                            foreach (KeyValuePair<string, string> pair in search.Skipped)
                            {
                                skipped.Append(JsonValue.NewObject().Add("library", pair.Key).Add("reason", pair.Value));
                            }

                            result.Add("skipped_libraries", skipped);
                        }

                        if (search.Hits.Count == 0)
                        {
                            result.Add("hint", "Nothing matched. Try a shorter or English name (library files are usually named in English, e.g. \"Table\", \"Cabinet\").");
                        }

                        return result;
                    };
                });
        }

        private static ToolSpec Load()
        {
            ObjectSchema schema = new ObjectSchema()
                .Required("library", Schema.Name("From find_library_families."))
                .Required("rfa", new StringSchema("From find_library_families.", 1, ToolLimits.MaxLibraryPathChars))
                .Optional("types", new ArraySchema("Load only these types (needed if type_catalog).", Schema.Name("Type name."), 1, ToolLimits.MaxFamilyTypesPerLoad));

            return new ToolSpec(
                LoadFamily,
                "Load a family file found by find_library_families into the project, one undo step. Never replaces a family already in the project. Returns its types and placement.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    string library = Args.Str(args, "library")!;
                    string path = Args.Str(args, "rfa")!.Replace('\\', '/');
                    List<string> types = args["types"].IsMissing
                        ? new List<string>()
                        : args["types"].Items.Select(t => (t.AsString ?? string.Empty).Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    if (!LibraryIndex.IsFamilyFile(Path.GetFileName(path.Replace('\\', '/').Split('/').Last())))
                    {
                        throw new ToolException(LibraryErrors.NotAFamilyFile(path));
                    }

                    if (path.StartsWith("/", StringComparison.Ordinal) || path.StartsWith("\\", StringComparison.Ordinal) || path.IndexOf(':') >= 0)
                    {
                        throw new ToolException("rfa: give the path relative to the library, exactly as find_library_families returned it. Nothing was loaded.");
                    }

                    return context =>
                    {
                        FamilyLibrarySession session = context.Backend.FamilyLibrary;
                        LibraryRoot root = FindRoot(context, library);
                        string? rootProblem = LibraryIndex.RootProblem(root, out string fullRoot);
                        if (rootProblem != null)
                        {
                            throw new ToolException("library \"" + root.Name + "\": " + rootProblem + " Nothing was loaded.");
                        }

                        string? pathProblem = SafePaths.Problem(fullRoot, path, out string full);
                        if (pathProblem != null)
                        {
                            throw new ToolException("rfa: " + pathProblem + " Use rfa exactly as find_library_families returned it. Nothing was loaded.");
                        }

                        if (!session.WasFound(root.Name, path))
                        {
                            throw new ToolException(LibraryErrors.NotFoundBefore(root.Name, path));
                        }

                        FileInfo file = new FileInfo(full);
                        if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0)
                        {
                            throw new ToolException("rfa: the file is no longer there. Call find_library_families again. Nothing was loaded.");
                        }

                        string? fileProblem = FileProblem(file.Length, context.Backend.ReadFamilyFileVersion(full), RunningVersion(context));
                        if (fileProblem != null)
                        {
                            throw new ToolException("This family cannot be loaded: " + fileProblem + " Nothing was loaded.");
                        }

                        string familyName = LibraryIndex.FamilyNameOf(full);
                        string? existing = context.Backend.GetLoadedFamilyNames().FirstOrDefault(n => string.Equals(n, familyName, StringComparison.OrdinalIgnoreCase));
                        if (existing != null)
                        {
                            throw new ToolException(LibraryErrors.AlreadyLoaded(existing));
                        }

                        if (types.Count == 0 && LibraryIndex.HasTypeCatalog(full))
                        {
                            throw new ToolException("This family has a type catalog with many types: pass types with the type names to load "
                                + "(ask the user which sizes). Nothing was loaded.");
                        }

                        if (!session.TryReserveLoad())
                        {
                            throw new ToolException(LibraryErrors.TooManyLoads);
                        }

                        LoadedFamily loaded;
                        WriteOutcome<LoadedFamily> outcome;
                        try
                        {
                            var intent = new WriteIntent(LoadFamily, 1 + types.Count, false,
                                "Nạp family " + OneLineText.Flatten(familyName) + " từ thư viện " + OneLineText.Flatten(root.Name)
                                + (types.Count > 0 ? " (" + Count(types.Count) + " loại)." : "."),
                                details: types.Count > 0 ? types.Select(t => OneLineText.Flatten(t)).ToList() : null);
                            outcome = context.Write(intent, writer => writer.LoadLibraryFamily(new FamilyLoadRequest
                            {
                                FullPath = full,
                                FamilyName = familyName,
                                TypeNames = types,
                            }));
                            loaded = outcome.Value;
                        }
                        catch
                        {
                            session.ReleaseLoad();
                            throw;
                        }

                        JsonValue typeList = JsonValue.NewArray();
                        foreach (string type in loaded.TypeNames)
                        {
                            typeList.Append(JsonValue.From(loaded.FamilyName + ": " + type));
                        }

                        return DrawTools.Result(LoadFamily, outcome.Warnings, JsonValue.NewObject()
                            .Add("family", loaded.FamilyName)
                            .Add("category", loaded.Category)
                            .Add("placement", ReadTools.PlacementName(loaded.Placement))
                            .Add("types", typeList)
                            .Add("place_with", PlaceWith(loaded.Placement)));
                    };
                });
        }

        /// <summary>Lệnh đặt hợp với cách đặt của family.</summary>
        internal static string PlaceWith(PlacementKind placement)
        {
            switch (placement)
            {
                case PlacementKind.OneLevel:
                case PlacementKind.TwoLevels:
                    return "place_family_instance";
                case PlacementKind.Hosted:
                case PlacementKind.WorkPlane:
                    return "place_hosted_families";
                default:
                    return "none (this placement is not supported by the add-in)";
            }
        }

        private static LibraryRoot FindRoot(ToolContext context, string name)
        {
            IReadOnlyList<LibraryRoot> roots = context.Backend.GetLibraryRoots();
            LibraryRoot? root = roots.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.Ordinal))
                ?? roots.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
            if (root == null)
            {
                throw new ToolException("library: " + ToolErrors.NotFound("library", name, roots.Select(r => r.Name)) + " Nothing was loaded.");
            }

            return root;
        }

        /// <summary>Lý do không nạp được (tiếng Anh), hoặc null.</summary>
        private static string? FileProblem(long sizeBytes, FamilyFileVersion version, int running)
        {
            if (sizeBytes > (long)ToolLimits.MaxFamilyFileMb * BytesPerKb * BytesPerKb)
            {
                return "the file is larger than " + Count(ToolLimits.MaxFamilyFileMb) + " MB.";
            }

            if (!version.Readable)
            {
                return "Revit cannot read which version saved the file (newer or damaged file).";
            }

            if (version.SavedInLaterVersion
                || (running > 0 && int.TryParse(version.Format, NumberStyles.Integer, CultureInfo.InvariantCulture, out int saved) && saved > running))
            {
                return "it was saved in Revit " + version.Format + ", newer than this Revit.";
            }

            return null;
        }

        private static int RunningVersion(ToolContext context) =>
            int.TryParse(context.Backend.GetModelInfo().RevitVersion, NumberStyles.Integer, CultureInfo.InvariantCulture, out int version) ? version : 0;

        private static string Count(int value) => value.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Đợt nâng cấp 2, bước M5: câu lỗi gửi Claude của thư viện family (tiếng Anh, có gợi ý).</summary>
    internal static class LibraryErrors
    {
        public const string NoLibraries = "Revit has no family library folder set on this computer (Revit Options > File Locations > Places). "
            + "Since Revit 2023 the standard library is a separate download: ask the user to install it or add a library folder, then try again.";

        public static readonly string TooManyLoads = "This chat message already loaded " + ToolLimits.MaxFamilyLoadsPerTurn.ToString(CultureInfo.InvariantCulture)
            + " families, the most allowed in one message. Tell the user what was loaded; they can ask for more in a new message. Nothing was loaded.";

        public static string NotAFamilyFile(string path) =>
            "rfa: \"" + OneLineText.Flatten(path) + "\" is not a family file (.rfa). Use rfa from find_library_families. Nothing was loaded.";

        public static string NotFoundBefore(string library, string path) =>
            "rfa: \"" + OneLineText.Flatten(path) + "\" in library \"" + library + "\" was not returned by find_library_families in this session. "
            + "Call find_library_families first and use rfa exactly as returned. Nothing was loaded.";

        public static string AlreadyLoaded(string family) =>
            "A family named \"" + family + "\" is already in the project; it was not loaded again (nothing is replaced). "
            + "Use its types from list_types kind=family.";
    }
}
