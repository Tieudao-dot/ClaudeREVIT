using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Tools.M0;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M5
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M5: <c>find_library_families</c> và <c>load_family</c> trên thư viện giả dựng lúc chạy trong thư mục tạm
    /// (không có file family thật của Autodesk). Chỉ thư mục thư viện Revit khai, không đường mạng, không lối tắt; chỉ file đã trả trong
    /// kết quả tìm; không quá cỡ, không mới hơn đời Revit đang chạy; không nạp đè; tối đa 10 lần nạp mỗi lượt; một bước Ctrl+Z.
    /// </summary>
    public sealed class M5LibraryTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        private readonly M5Library _lib = new M5Library();

        public M5LibraryTests()
        {
            _lib.On(_h.Revit);
        }

        public void Dispose()
        {
            _h.Dispose();
            _lib.Dispose();
        }

        private static string Find(string name, string? folder = null, int? limit = null, int? offset = null) =>
            "{\"name_contains\":\"" + name + "\"" + (folder == null ? string.Empty : ",\"folder_contains\":\"" + folder + "\"")
            + (limit == null ? string.Empty : ",\"limit\":" + limit) + (offset == null ? string.Empty : ",\"offset\":" + offset) + "}";

        private static string Load(string rfa, string library = "Metric Library", params string[] types) =>
            "{\"library\":\"" + library + "\",\"rfa\":\"" + rfa + "\"" + (types.Length == 0 ? string.Empty : ",\"types\":[\"" + string.Join("\",\"", types) + "\"]") + "}";

        [Fact]
        public void Find_MatchesNamesAndFolders_IgnoringCase_OnlyFamilyFiles()
        {
            _lib.Add("Furniture/Tables/M_Table-Dining Round w Chairs.rfa");
            _lib.Add("Furniture/Tables/M_Table-Coffee.rfa");
            _lib.Add("Furniture/Tables/M_Table-Coffee.0001.rfa"); // bản sao lưu của Revit: bỏ qua
            _lib.Add("Furniture/Tables/table notes.txt");
            _lib.Add("Casework/M_Table Base Cabinet.rfa", category: "Casework");
            File.WriteAllText(Path.Combine(_lib.Root, "Furniture", "Tables", "M_Table-Coffee.txt"), "type catalog");

            JsonValue all = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("TABLE"));
            Assert.Equal(3, all["total"].AsInt64);
            Assert.Equal(new[] { "Casework/M_Table Base Cabinet.rfa", "Furniture/Tables/M_Table-Coffee.rfa", "Furniture/Tables/M_Table-Dining Round w Chairs.rfa" },
                all["families"].Items.Select(f => f["rfa"].AsString));
            Assert.All(all["families"].Items, f => Assert.Equal("Metric Library", f["library"].AsString));
            Assert.All(all["families"].Items, f => Assert.Equal(true, f["loadable"].AsBoolean));
            Assert.All(all["families"].Items, f => Assert.Equal("2024", f["revit"].AsString));
            Assert.Equal(true, all["families"].Items.Single(f => f["rfa"].AsString!.EndsWith("Coffee.rfa", StringComparison.Ordinal))["type_catalog"].AsBoolean);
            Assert.True(all["note"].IsMissing);

            JsonValue furniture = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("table", "furniture/TABLES"));
            Assert.Equal(2, furniture["total"].AsInt64);

            JsonValue none = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("Bàn"));
            Assert.Equal(0, none["total"].AsInt64);
            Assert.Contains("English", none["hint"].AsString);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void Find_Pages_WithLimitAndOffset()
        {
            for (int i = 0; i < 7; i++)
            {
                _lib.Add("Chairs/M_Chair-" + i + ".rfa");
            }

            JsonValue first = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("chair", limit: 3));
            Assert.Equal(7, first["total"].AsInt64);
            Assert.Equal(3, first["families"].Items.Count());
            Assert.Contains("4 more results. Call again with offset=3", first["note"].AsString);
            JsonValue last = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("chair", limit: 3, offset: 6));
            Assert.Equal("Chairs/M_Chair-6.rfa", Assert.Single(last["families"].Items)["rfa"].AsString);
            Assert.True(last["note"].IsMissing);
            JsonValue past = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("chair", offset: 20));
            Assert.Empty(past["families"].Items);
            Assert.Contains("past the end", past["note"].AsString);
        }

        [Fact]
        public void Find_ReportsNewerAndUnreadableFiles_AsNotLoadable()
        {
            _lib.Add("Lighting/M_Downlight-2030.rfa", format: "2030");
            _lib.Add("Lighting/M_Downlight-Broken.rfa", format: null);
            List<JsonValue> found = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("downlight"))["families"].Items.ToList();
            Assert.Equal("2030", found[0]["revit"].AsString);
            Assert.Equal(false, found[0]["loadable"].AsBoolean);
            Assert.Contains("newer than this Revit", found[0]["why_not"].AsString);
            Assert.Equal("unknown", found[1]["revit"].AsString);
            Assert.Contains("cannot read", found[1]["why_not"].AsString);
        }

        [Fact]
        public void Find_WithoutLibraries_SaysHowToGetOne_WithoutAnError()
        {
            _h.Revit.M5LibraryRoots.Clear();
            JsonValue result = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("table"));
            Assert.Equal(0, result["total"].AsInt64);
            Assert.Contains("File Locations > Places", result["hint"].AsString);
        }

        [Fact]
        public void Find_SkipsMissingAndNetworkLibraries_AndSaysWhy()
        {
            _lib.Add("Doors/M_Door-Single.rfa");
            _h.Revit.M5LibraryRoots.Add(new LibraryRoot("Office Share", @"\\fileserver\revit\library"));
            _h.Revit.M5LibraryRoots.Add(new LibraryRoot("Gone", Path.Combine(_lib.Root, "does-not-exist")));
            JsonValue result = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("door"));
            Assert.Equal(1, result["total"].AsInt64);
            List<JsonValue> skipped = result["skipped_libraries"].Items.ToList();
            Assert.Equal(new[] { "Office Share", "Gone" }, skipped.Select(s => s["library"].AsString));
            Assert.All(skipped, s => Assert.False(string.IsNullOrEmpty(s["reason"].AsString)));
        }

        [Fact]
        public void Find_DoesNotFollowLinks_AndStopsAtTheDepthLimit()
        {
            using (var outside = new M0TempFolder())
            {
                File.WriteAllText(Path.Combine(outside.Path, "M_Secret-Desk.rfa"), "format=2024\n");
                Directory.CreateDirectory(Path.Combine(_lib.Root, "Links"));
                string link = Path.Combine(_lib.Root, "Links", "outside");
                bool linked = M0TempFolder.TryDirectoryLink(link, outside.Path);
                try
                {
                    string deep = string.Join("/", Enumerable.Range(0, ToolLimits.MaxLibrarySearchDepth + 1).Select(i => "d" + i));
                    _lib.Add(deep + "/M_Desk-Deep.rfa");
                    _lib.Add("M_Desk-Top.rfa");

                    JsonValue result = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("desk"));
                    Assert.Equal(new[] { "M_Desk-Top.rfa" }, result["families"].Items.Select(f => f["rfa"].AsString));
                    Assert.Contains("deeper than " + ToolLimits.MaxLibrarySearchDepth, result["incomplete"].AsString);
                    if (!linked)
                    {
                        Assert.False(RuntimeInformation.IsOSPlatform(OSPlatform.Linux), "Linux phải tạo được symlink");
                    }

                    // Thư viện là lối tắt: bỏ cả thư viện.
                    if (linked)
                    {
                        _h.Revit.M5LibraryRoots.Add(new LibraryRoot("Linked", Path.Combine(_lib.Root, "Links", "outside")));
                        JsonValue again = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("secret"));
                        Assert.Equal(0, again["total"].AsInt64);
                        Assert.Equal("Linked", Assert.Single(again["skipped_libraries"].Items)["library"].AsString);
                    }
                }
                finally
                {
                    if (linked)
                    {
                        Directory.Delete(link, false); // xoá lối tắt trước, để dọn thư viện không đi theo nó
                    }
                }
            }
        }

        [Fact]
        public void Search_StopsAfterTheFileLimit_AndSaysItIsIncomplete()
        {
            for (int i = 0; i < 12; i++)
            {
                _lib.Add("A/M_Lamp-" + i.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ".rfa");
            }

            LibrarySearch partial = LibraryIndex.Search(new[] { _lib.AsRoot }, "lamp", null, 5);
            Assert.True(partial.StoppedEarly);
            Assert.Equal(5, partial.Scanned);
            Assert.Equal(5, partial.Hits.Count);
            LibrarySearch whole = LibraryIndex.Search(new[] { _lib.AsRoot }, "lamp", null);
            Assert.False(whole.StoppedEarly);
            Assert.Equal(12, whole.Hits.Count);
            Assert.Equal("A/M_Lamp-00.rfa", whole.Hits[0].RelativePath);
        }

        [Fact]
        public void Load_AfterFind_OneUndoStep_TypesAndPlacementReturned_UndoRemovesIt()
        {
            _lib.Add("Lighting/M_Wall Sconce.rfa", category: "Lighting Fixtures", placement: "hosted", types: "60W|100W");
            _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("sconce"));
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(4000, 0));
            string before = _h.Revit.Fingerprint();

            JsonValue loaded = _h.Ok(LibraryFamilyTools.LoadFamily, Load("Lighting/M_Wall Sconce.rfa"));
            Assert.Equal("M_Wall Sconce", loaded["family"].AsString);
            Assert.Equal("Lighting Fixtures", loaded["category"].AsString);
            Assert.Equal("hosted", loaded["placement"].AsString);
            Assert.Equal(new[] { "M_Wall Sconce: 100W", "M_Wall Sconce: 60W" }, loaded["types"].Items.Select(t => t.AsString));
            Assert.Equal("place_hosted_families", loaded["place_with"].AsString);
            Assert.Equal(new[] { ToolNames.TransactionName(LibraryFamilyTools.LoadFamily) }, _h.Revit.Committed);
            Assert.Equal(1, _h.Revit.FamilyLibrary.LoadsInTurn);

            // Loại vừa nạp dùng được ngay để đặt gắn chủ.
            _h.Ok(HostedFamilyTools.PlaceHostedFamilies, "{\"family_type\":\"M_Wall Sconce: 60W\",\"instances\":[{\"host_id\":" + wall.Id + ",\"along_mm\":2000,\"elevation_mm\":2000}]}");
            _h.Revit.Undo();

            Assert.Equal(ToolNames.TransactionName(LibraryFamilyTools.LoadFamily), _h.Revit.Undo());
            _h.Revit.M5SyncTypes();
            Assert.DoesNotContain(_h.Revit.Types, t => t.FamilyName == "M_Wall Sconce");
            Assert.DoesNotContain(_h.Revit.Elements, e => e.Name.StartsWith("M_Wall Sconce", StringComparison.Ordinal));
            Assert.Equal(before, _h.Revit.Fingerprint());
        }

        [Fact]
        public void Load_OnlyFilesReturnedByFind_InsideTheLibrary()
        {
            _lib.Add("Furniture/M_Sofa.rfa");
            string error = _h.Fail(LibraryFamilyTools.LoadFamily, Load("Furniture/M_Sofa.rfa"));
            Assert.Contains("was not returned by find_library_families", error);

            _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("sofa"));
            Assert.Contains("Use rfa exactly", _h.Fail(LibraryFamilyTools.LoadFamily, Load("Furniture/../../M_Sofa.rfa")));
            Assert.Contains("relative to the library", _h.Fail(LibraryFamilyTools.LoadFamily, Load(_lib.Root.Replace("\\", "/") + "/Furniture/M_Sofa.rfa")));
            Assert.Contains("relative to the library", _h.Fail(LibraryFamilyTools.LoadFamily, Load("C:/Furniture/M_Sofa.rfa")));
            Assert.Contains("relative to the library", _h.Fail(LibraryFamilyTools.LoadFamily, Load("\\\\\\\\server\\\\share\\\\M_Sofa.rfa")));
            Assert.Contains("not a family file", _h.Fail(LibraryFamilyTools.LoadFamily, Load("Furniture/M_Sofa.txt")));
            Assert.Contains("not a family file", _h.Fail(LibraryFamilyTools.LoadFamily, Load("Furniture/M_Sofa.rvt")));
            string library = _h.Fail(LibraryFamilyTools.LoadFamily, Load("Furniture/M_Sofa.rfa", "Imperial Library"));
            Assert.Contains("Metric Library", library);

            // Tên thư viện không phân biệt hoa thường; dấu phân cách '\' cũng nhận.
            _h.Ok(LibraryFamilyTools.LoadFamily, Load("Furniture\\\\M_Sofa.rfa", "metric library"));
            Assert.Single(_h.Revit.Committed);
        }

        [Fact]
        public void Load_RefusesLargeNewerAndUnreadableFiles()
        {
            string big = _lib.Add("Big/M_Huge.rfa");
            using (var stream = new FileStream(big, FileMode.Open, FileAccess.Write))
            {
                stream.SetLength(((long)ToolLimits.MaxFamilyFileMb * 1024 * 1024) + 1);
            }

            _lib.Add("Big/M_Future.rfa", format: "2027");
            _lib.Add("Big/M_Broken.rfa", format: null);
            JsonValue found = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("M_", "big"));
            Assert.Contains("larger than " + ToolLimits.MaxFamilyFileMb + " MB", found["families"].Items.Single(f => f["rfa"].AsString == "Big/M_Huge.rfa")["why_not"].AsString);

            Assert.Contains("larger than", _h.Fail(LibraryFamilyTools.LoadFamily, Load("Big/M_Huge.rfa")));
            Assert.Contains("saved in Revit 2027, newer than this Revit", _h.Fail(LibraryFamilyTools.LoadFamily, Load("Big/M_Future.rfa")));
            Assert.Contains("cannot read", _h.Fail(LibraryFamilyTools.LoadFamily, Load("Big/M_Broken.rfa")));
            Assert.Empty(_h.Revit.Committed);
            Assert.Equal(0, _h.Revit.FamilyLibrary.LoadsInTurn);
        }

        [Fact]
        public void Load_NeverReplacesAFamilyAlreadyInTheProject()
        {
            _lib.Add("Furniture/M_Table.rfa");
            _lib.Add("Furniture/M_Bench.rfa");
            _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("M_"));
            Assert.Contains("\"M_Table\" is already in the project", _h.Fail(LibraryFamilyTools.LoadFamily, Load("Furniture/M_Table.rfa")));

            _h.Ok(LibraryFamilyTools.LoadFamily, Load("Furniture/M_Bench.rfa"));
            Assert.Contains("already in the project", _h.Fail(LibraryFamilyTools.LoadFamily, Load("Furniture/M_Bench.rfa")));
            Assert.Single(_h.Revit.Committed);
            Assert.Single(_h.Revit.M5LoadedFiles);
        }

        [Fact]
        public void Load_TypeCatalogFamilies_NeedTypes_AndUnknownTypesRollBack()
        {
            _lib.Add("Structure/M_W Shapes.rfa", category: "Structural Framing", placement: "work_plane", types: "W310X38.7|W360X44|W410X53");
            File.WriteAllText(Path.Combine(_lib.Root, "Structure", "M_W Shapes.txt"), ",Weight##OTHER##\n");
            _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("shapes"));
            string before = _h.Revit.Fingerprint();

            Assert.Contains("pass types", _h.Fail(LibraryFamilyTools.LoadFamily, Load("Structure/M_W Shapes.rfa")));
            Assert.Contains("W999", _h.Fail(LibraryFamilyTools.LoadFamily, Load("Structure/M_W Shapes.rfa", "Metric Library", "W360X44", "W999")));
            Assert.Equal(new[] { ToolNames.TransactionName(LibraryFamilyTools.LoadFamily) }, _h.Revit.RolledBack);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Equal(0, _h.Revit.FamilyLibrary.LoadsInTurn);

            JsonValue loaded = _h.Ok(LibraryFamilyTools.LoadFamily, Load("Structure/M_W Shapes.rfa", "Metric Library", "w360x44", "W410X53"));
            Assert.Equal(new[] { "M_W Shapes: W360X44", "M_W Shapes: W410X53" }, loaded["types"].Items.Select(t => t.AsString));
            Assert.Equal(3, _h.Log.Last.ElementCount);
        }

        [Fact]
        public void Load_AtMostTenPerChatMessage_FailedLoadsDoNotCount()
        {
            for (int i = 0; i <= ToolLimits.MaxFamilyLoadsPerTurn; i++)
            {
                _lib.Add("Plants/M_Plant-" + i + ".rfa");
            }

            _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("plant"));
            // Lần Revit từ chối (rollback) không tính vào số lần nạp của lượt.
            _h.Revit.FailAtWrite = 1;
            _h.Fail(LibraryFamilyTools.LoadFamily, Load("Plants/M_Plant-0.rfa"));
            _h.Revit.FailAtWrite = null;
            Assert.Equal(0, _h.Revit.FamilyLibrary.LoadsInTurn);

            for (int i = 0; i < ToolLimits.MaxFamilyLoadsPerTurn; i++)
            {
                _h.Ok(LibraryFamilyTools.LoadFamily, Load("Plants/M_Plant-" + i + ".rfa"));
            }

            string error = _h.Fail(LibraryFamilyTools.LoadFamily, Load("Plants/M_Plant-" + ToolLimits.MaxFamilyLoadsPerTurn + ".rfa"));
            Assert.Contains("already loaded " + ToolLimits.MaxFamilyLoadsPerTurn + " families", error);
            Assert.Equal(ToolLimits.MaxFamilyLoadsPerTurn, _h.Revit.Committed.Count);

            _h.Revit.FamilyLibrary.NewChatMessage();
            _h.Ok(LibraryFamilyTools.LoadFamily, Load("Plants/M_Plant-" + ToolLimits.MaxFamilyLoadsPerTurn + ".rfa"));
        }

        [Fact]
        public void Load_DeclaresTheFamilyAndEachNamedType_ToTheGate()
        {
            _lib.Add("Furniture/M_Desk.rfa", types: "A|B");
            _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("desk"));
            _h.Ok(LibraryFamilyTools.LoadFamily, Load("Furniture/M_Desk.rfa", "Metric Library", "A"));
            CommandLogEntry entry = _h.Log.Last;
            Assert.Equal(2, entry.ElementCount);
            Assert.Equal(LibraryFamilyTools.LoadFamily, entry.Tool);
        }
    }
}
