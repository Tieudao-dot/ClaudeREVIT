using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tests.Tools.M0;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M5
{
    /// <summary>
    /// Đợt nâng cấp 2, bước test M5 (lượt B): thử phá ba lệnh M5 từ ngoài vào: lối tắt đổi giữa lúc tìm và lúc nạp, tên thiết bị,
    /// chữ Unicode, nạp xen kẽ lần lỗi và lần thành công, số lạ, chủ là tường kính / tường xếp chồng. Thư viện giả dựng lúc chạy.
    /// </summary>
    public sealed class M5TestAttackTests : IDisposable
    {
        private const string Lamp = "M_Wall Lamp: Standard";

        private readonly ToolHarness _h = new ToolHarness();

        private readonly M5Library _lib = new M5Library();

        public M5TestAttackTests()
        {
            _lib.On(_h.Revit);
        }

        public void Dispose()
        {
            _h.Dispose();
            _lib.Dispose();
        }

        private static string Find(string name) => "{\"name_contains\":\"" + name + "\"}";

        private static string Load(string rfa, string library = "Metric Library") => "{\"library\":\"" + library + "\",\"rfa\":\"" + rfa + "\"}";

        private static string Place(string host, string rest) =>
            "{\"family_type\":\"" + Lamp + "\",\"instances\":[{\"host_id\":" + host + "," + rest + "}]}";

        private static bool TryFileLink(string link, string target)
        {
#if NET6_0_OR_GREATER
            try
            {
                File.CreateSymbolicLink(link, target);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
#else
            return false; // net48: lối tắt tệp không có sẵn; bản thư mục (junction) bên dưới vẫn chạy
#endif
        }

        [Fact]
        public void Load_FileSwappedForALinkAfterTheSearch_IsRefused_NothingLoaded()
        {
            using (var outside = new M0TempFolder())
            {
                string target = Path.Combine(outside.Path, "M_Real.rfa");
                File.WriteAllText(target, "format=2024\ncategory=Furniture\nplacement=one_level\ntypes=A\n");
                string path = _lib.Add("Furniture/M_Swap-Desk.rfa");
                _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("swap"));

                File.Delete(path);
                bool linked = TryFileLink(path, target);
                Assert.True(linked || !RuntimeInformation.IsOSPlatform(OSPlatform.Linux), "Linux phải tạo được symlink");
                if (!linked)
                {
                    return;
                }

                string error = _h.Fail(LibraryFamilyTools.LoadFamily, Load("Furniture/M_Swap-Desk.rfa"));
                Assert.Contains("Nothing was loaded", error);
                Assert.Empty(_h.Revit.Committed);
                Assert.Empty(_h.Revit.M5LoadedFiles);
                Assert.Equal(0, _h.Revit.FamilyLibrary.LoadsInTurn);
            }
        }

        [Fact]
        public void Load_FolderSwappedForAJunctionAfterTheSearch_IsRefused()
        {
            using (var outside = new M0TempFolder())
            {
                File.WriteAllText(Path.Combine(outside.Path, "M_Swap-Chair.rfa"), "format=2024\ncategory=Furniture\nplacement=one_level\ntypes=A\n");
                _lib.Add("Chairs/M_Swap-Chair.rfa");
                _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("swap"));

                string dir = Path.Combine(_lib.Root, "Chairs");
                Directory.Delete(dir, true);
                bool linked = M0TempFolder.TryDirectoryLink(dir, outside.Path);
                Assert.True(linked || !RuntimeInformation.IsOSPlatform(OSPlatform.Linux), "Linux phải tạo được symlink");
                if (!linked)
                {
                    return;
                }

                try
                {
                    Assert.Contains("Nothing was loaded", _h.Fail(LibraryFamilyTools.LoadFamily, Load("Chairs/M_Swap-Chair.rfa")));
                    Assert.Empty(_h.Revit.M5LoadedFiles);
                }
                finally
                {
                    Directory.Delete(dir, false);
                }
            }
        }

        [Theory]
        [InlineData("CON.rfa")]
        [InlineData("Con.rfa")]
        [InlineData("NUL.rfa")]
        [InlineData("COM1.rfa")]
        [InlineData("LPT9.rfa")]
        [InlineData("Furniture/AUX.rfa")]
        [InlineData("Furniture/CON/M_Chair.rfa")]
        [InlineData("Furniture/M_Chair.rfa.")]
        [InlineData("Furniture/M_Chair.rfa:stream")]
        [InlineData("Furniture/M_Chair.rfa\u0000")]
        [InlineData("Furniture/../M_Chair.rfa")]
        [InlineData("\\\\server\\share\\M_Chair.rfa")]
        [InlineData("//server/share/M_Chair.rfa")]
        [InlineData("/etc/passwd.rfa")]
        [InlineData("C:/Users/x/M_Chair.rfa")]
        public void Load_HostilePaths_AreRefused_EvenIfTheNameLooksFound(string rfa)
        {
            _lib.Add("Furniture/M_Chair.rfa");
            _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("chair"));
            string json = "{\"library\":\"Metric Library\",\"rfa\":" + JsonValue.From(rfa).ToJson() + "}";
            McpToolResult result = _h.Call(LibraryFamilyTools.LoadFamily, json);
            Assert.True(result.IsError, result.Text);
            Assert.Empty(_h.Revit.Committed);
            Assert.Empty(_h.Revit.M5LoadedFiles);
        }

        [Fact]
        public void DeviceNamedFileOnDisk_IsNeverLoaded_AndSearchStillWorks()
        {
            _lib.Add("Furniture/M_Chair.rfa");
            _lib.Add("Furniture/CON.rfa");
            JsonValue found = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("con"));
            string error = _h.Fail(LibraryFamilyTools.LoadFamily, Load("Furniture/CON.rfa"));
            Assert.Contains("Nothing was loaded", error);
            Assert.True(found["total"].AsInt64 >= 0);
            Assert.Empty(_h.Revit.M5LoadedFiles);
        }

        [Fact]
        public void Unicode_NamesAreFoundAndLoaded_AndHomoglyphNamesAreNot()
        {
            _lib.Add("Nội thất/Bàn ăn tròn – 圆桌.rfa");
            JsonValue found = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("bàn ăn"));
            Assert.Equal(1, found["total"].AsInt64);
            string rfa = found["families"].Items.Single()["rfa"].AsString!;
            Assert.Equal("Nội thất/Bàn ăn tròn – 圆桌.rfa", rfa);

            // Cùng chữ nhưng ký tự khác (Cyrillic "а" thay "a"): không có trong kết quả tìm ⇒ từ chối.
            string fake = rfa.Replace('a', '\u0430');
            Assert.Contains("find_library_families", _h.Fail(LibraryFamilyTools.LoadFamily, Load(fake)));

            JsonValue loaded = _h.Ok(LibraryFamilyTools.LoadFamily, Load(rfa));
            Assert.Equal("Bàn ăn tròn – 圆桌", loaded["family"].AsString);
            Assert.Single(_h.Revit.Committed);
        }

        [Fact]
        public void Load_ElevenAttempts_ErrorsDoNotCount_TenthSucceeds_EleventhIsRefused_NewMessageResets()
        {
            for (int i = 0; i < 12; i++)
            {
                _lib.Add("P/M_Plant-" + i + ".rfa");
            }

            _lib.Add("P/M_Old.rfa", format: "2099"); // đời mới hơn: lỗi, không tính
            _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("m_"));
            int ok = 0;
            for (int i = 0; i < 11; i++)
            {
                _h.Fail(LibraryFamilyTools.LoadFamily, Load("P/M_Old.rfa"));
                _h.Fail(LibraryFamilyTools.LoadFamily, Load("P/Missing-" + i + ".rfa"));
                McpToolResult r = _h.Call(LibraryFamilyTools.LoadFamily, Load("P/M_Plant-" + i + ".rfa"));
                if (!r.IsError)
                {
                    ok++;
                }
            }

            Assert.Equal(ToolLimits.MaxFamilyLoadsPerTurn, ok);
            Assert.Equal(ToolLimits.MaxFamilyLoadsPerTurn, _h.Revit.Committed.Count);
            Assert.Equal(ToolLimits.MaxFamilyLoadsPerTurn, _h.Revit.FamilyLibrary.LoadsInTurn);

            _h.Revit.FamilyLibrary.NewChatMessage();
            _h.Ok(LibraryFamilyTools.LoadFamily, Load("P/M_Plant-10.rfa"));
            Assert.Equal(1, _h.Revit.FamilyLibrary.LoadsInTurn);
        }

        [Fact]
        public void Load_DeclinedByTheUser_DoesNotUseUpTheTurnCount()
        {
            _lib.Add("P/M_Plant-A.rfa");
            _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("plant"));
            _h.Revit.FailAtWrite = 1;
            _h.Fail(LibraryFamilyTools.LoadFamily, Load("P/M_Plant-A.rfa"));
            _h.Revit.FailAtWrite = null;
            Assert.Equal(0, _h.Revit.FamilyLibrary.LoadsInTurn);
        }

        [Theory]
        [InlineData("{\"name_contains\":\"\"}")]
        [InlineData("{\"name_contains\":\"a\",\"limit\":0}")]
        [InlineData("{\"name_contains\":\"a\",\"limit\":-3}")]
        [InlineData("{\"name_contains\":\"a\",\"limit\":1e308}")]
        [InlineData("{\"name_contains\":\"a\",\"limit\":51}")]
        [InlineData("{\"name_contains\":\"a\",\"offset\":-1}")]
        [InlineData("{\"name_contains\":\"a\",\"offset\":1.5}")]
        [InlineData("{\"name_contains\":\"a\",\"offset\":1e300}")]
        [InlineData("{\"name_contains\":123}")]
        [InlineData("{}")]
        public void Find_BadArguments_AreRefused_WithoutTouchingTheDisk(string json)
        {
            McpToolResult result = _h.Call(LibraryFamilyTools.FindLibraryFamilies, json);
            Assert.True(result.IsError, result.Text);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void Find_VeryLongName_AndWildcardCharacters_AreJustText()
        {
            _lib.Add("A/M_Chair.rfa");
            string longName = new string('x', 5000);
            McpToolResult tooLong = _h.Call(LibraryFamilyTools.FindLibraryFamilies, Find(longName));
            Assert.True(tooLong.IsError);
            foreach (string pattern in new[] { "*", "?", "..", "%", "[a-z]", "M_*" })
            {
                JsonValue r = _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find(pattern));
                Assert.Equal(0, r["total"].AsInt64);
            }
        }

        [Fact]
        public void Load_TypesBadArguments_AreRefused()
        {
            _lib.Add("P/M_Plant.rfa", types: "A|B");
            _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("plant"));
            string tooMany = string.Join(",", Enumerable.Range(0, ToolLimits.MaxFamilyTypesPerLoad + 1).Select(i => "\"T" + i + "\""));
            foreach (string types in new[] { "[]", "[\"\"]", "[" + tooMany + "]", "\"A\"", "[1]", "[null]" })
            {
                McpToolResult r = _h.Call(LibraryFamilyTools.LoadFamily, "{\"library\":\"Metric Library\",\"rfa\":\"P/M_Plant.rfa\",\"types\":" + types + "}");
                Assert.True(r.IsError, types + " => " + r.Text);
            }

            Assert.Empty(_h.Revit.Committed);
            Assert.Equal(0, _h.Revit.FamilyLibrary.LoadsInTurn);
        }

        [Fact]
        public void Load_RfaAsAnObjectOrArray_IsRefused()
        {
            _lib.Add("P/M_Plant.rfa");
            _h.Ok(LibraryFamilyTools.FindLibraryFamilies, Find("plant"));
            foreach (string rfa in new[] { "[\"P/M_Plant.rfa\"]", "{\"a\":1}", "null", "7" })
            {
                Assert.True(_h.Call(LibraryFamilyTools.LoadFamily, "{\"library\":\"Metric Library\",\"rfa\":" + rfa + "}").IsError, rfa);
            }
        }

        [Fact]
        public void Place_OnACurtainWall_IsRefused_WithAHint_ModelUnchanged()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            wall.Extra["m4.curtain"] = true;
            string before = _h.Revit.Fingerprint();
            string error = _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(wall.Id.ToString(CultureInfo.InvariantCulture), "\"along_mm\":1000,\"elevation_mm\":1000"));
            Assert.Contains("curtain wall", error);
            Assert.Contains("Nothing was changed", error);
            Assert.Contains("door or window", error);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void Place_OnAStackedWall_IsRefused()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            wall.Extra["nc1.stacked"] = true;
            string error = _h.Fail(HostedFamilyTools.PlaceHostedFamilies, Place(wall.Id.ToString(CultureInfo.InvariantCulture), "\"along_mm\":1000,\"elevation_mm\":1000"));
            Assert.Contains("stacked", error);
            Assert.Empty(_h.Revit.Committed);
        }

        [Theory]
        [InlineData("\"along_mm\":-1")]
        [InlineData("\"along_mm\":1e308")]
        [InlineData("\"along_mm\":\"NaN\"")]
        [InlineData("\"along_mm\":null")]
        [InlineData("\"along_mm\":100,\"elevation_mm\":1e9")]
        [InlineData("\"along_mm\":100,\"elevation_mm\":-1e-9")]
        [InlineData("\"along_mm\":100,\"side\":\"both\"")]
        [InlineData("\"along_mm\":100,\"side\":\"Exterior \"")]
        [InlineData("\"along_mm\":100,\"x_mm\":1")]
        public void Place_OnAWall_BadNumbers_AreRefused_NothingWritten(string rest)
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            string before = _h.Revit.Fingerprint();
            McpToolResult r = _h.Call(HostedFamilyTools.PlaceHostedFamilies, Place(wall.Id.ToString(CultureInfo.InvariantCulture), rest));
            Assert.True(r.IsError, rest + " => " + r.Text);
            Assert.Equal(before, _h.Revit.Fingerprint());
            Assert.Empty(_h.Revit.Committed);
        }

        [Theory]
        [InlineData("0")]
        [InlineData("-5")]
        [InlineData("1.5")]
        [InlineData("\"7\"")]
        [InlineData("9223372036854775807")]
        [InlineData("null")]
        public void Place_BadHostIds_AreRefused(string host)
        {
            McpToolResult r = _h.Call(HostedFamilyTools.PlaceHostedFamilies, Place(host, "\"along_mm\":100"));
            Assert.True(r.IsError, host + " => " + r.Text);
            Assert.Empty(_h.Revit.Committed);
        }

        [Fact]
        public void Place_EmptyOrDuplicateInstances_AndAMixOfGoodAndBadHosts_LeaveNothingBehind()
        {
            FakeElement wall = _h.Revit.AddWall(new XY(0, 0), new XY(6000, 0));
            string id = wall.Id.ToString(CultureInfo.InvariantCulture);
            Assert.True(_h.Call(HostedFamilyTools.PlaceHostedFamilies, "{\"family_type\":\"" + Lamp + "\",\"instances\":[]}").IsError);

            string before = _h.Revit.Fingerprint();
            string mixed = "{\"family_type\":\"" + Lamp + "\",\"instances\":[{\"host_id\":" + id + ",\"along_mm\":100},{\"host_id\":" + id + ",\"along_mm\":99999}]}";
            Assert.Contains("beyond the end", _h.Fail(HostedFamilyTools.PlaceHostedFamilies, mixed));
            Assert.Equal(before, _h.Revit.Fingerprint());

            // Cùng một điểm hai lần: cả hai được đặt (Revit tự báo trùng nếu cần), một bước Ctrl+Z.
            string twice = "{\"family_type\":\"" + Lamp + "\",\"instances\":[{\"host_id\":" + id + ",\"along_mm\":100},{\"host_id\":" + id + ",\"along_mm\":100}]}";
            Assert.Equal(2, _h.Ok(HostedFamilyTools.PlaceHostedFamilies, twice)["created"].AsInt64);
            Assert.Single(_h.Revit.Committed);
        }
    }
}
