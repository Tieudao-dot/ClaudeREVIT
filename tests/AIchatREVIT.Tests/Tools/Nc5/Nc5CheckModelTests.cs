using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc5
{
    /// <summary>
    /// Đợt nâng cấp N5: lệnh <c>check_model</c> trên Revit giả (luồng chính giả, cổng thật). Mô hình sạch ra 0 lỗi; mô hình có đủ
    /// bốn loại lỗi thì báo đủ; ngưỡng khe đúng biên; cắt số dòng nhưng báo tổng; lệnh chỉ đọc, không chạm cổng, không mở Transaction.
    /// </summary>
    public sealed class Nc5CheckModelTests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();

        public void Dispose()
        {
            Assert.Empty(_h.Revit.WrongThreadCalls);
            _h.Dispose();
        }

        private FakeRevit R => _h.Revit;

        // ---------------- Danh mục ----------------

        [Fact]
        public void CheckModel_IsRegistered_AfterTheEarlierGroups_ReadOnly_WithVietnameseName()
        {
            IReadOnlyList<ToolSpec> all = ToolCatalog.CreateAll();
            ToolSpec spec = all.Single(t => t.Name == CheckTools.CheckModel);
            Assert.False(spec.Writes);
            Assert.False(spec.Destructive);
            Assert.Equal("Kiểm lỗi mô hình", ToolNames.DisplayNames[CheckTools.CheckModel]);
            Assert.Contains(CheckTools.CheckModel, ToolNames.All);
            Assert.Single(ToolGroups.All, g => g.Name == "nc5-check");

            List<string> names = all.Select(t => t.Name).ToList();
            Assert.True(names.IndexOf(CheckTools.CheckModel) > names.IndexOf(ScheduleTools.CreateSchedule), "check_model phải đứng sau các nhóm lượt 1");

            // Mô tả nói đơn vị và ngưỡng lấy từ ToolLimits.
            Assert.Contains("mm", spec.Description);
            Assert.Contains(ToolContext.Text(ToolLimits.WallGapMaxMm) + " mm", spec.Description);
            Assert.Contains("Read-only", spec.Description);
            Assert.Equal(ToolLimits.MaxFindingsPerCheck, (int)spec.Schema.ToJson()["properties"]["limit"]["maximum"].AsDouble!.Value);
            Assert.Equal(CheckTools.AllChecks, spec.Schema.ToJson()["properties"]["checks"]["items"]["enum"].Items.Select(i => i.AsString));
        }

        // ---------------- Mô hình sạch: không báo nhầm ----------------

        [Fact]
        public void CleanModel_GivesZeroFindings_ForEveryCheck()
        {
            BuildCleanModel();
            JsonValue result = _h.Ok(CheckTools.CheckModel, "{}");

            Assert.Equal(0, result["total_findings"].AsInt64);
            foreach (string check in CheckTools.AllChecks)
            {
                Assert.Equal(0, result[check]["total"].AsInt64);
                Assert.Equal(0, result[check]["findings"].Count);
            }

            Assert.Equal(6, result["checked"]["walls"].AsInt64);
            Assert.Equal(2, result["checked"]["rooms"].AsInt64);
            Assert.Equal(2, result["checked"]["doors_and_windows"].AsInt64);
            Assert.True(result["checked"]["elements"].AsInt64 >= 10);
            Assert.StartsWith("No problems found", result["note"].AsString);
        }

        [Fact]
        public void CheckModel_IsReadOnly_DoesNotAskTheGate_OpensNoTransaction_AndIsLogged()
        {
            BuildModelWithEveryError();
            string before = R.Fingerprint();
            JsonValue result = _h.Ok(CheckTools.CheckModel, "{}");
            Assert.True(result["total_findings"].AsInt64 > 0);

            Assert.Equal(before, R.Fingerprint());
            Assert.Empty(R.Committed);
            Assert.Empty(R.RolledBack);
            Assert.Equal(0, R.UndoSteps);
            Assert.Empty(_h.Confirmation.Asked);
            Assert.False(R.InTransaction);
            Assert.Equal(CheckTools.CheckModel, _h.Log.Last.Tool);
        }

        [Fact]
        public void ReadOnlyDocument_StillAllowsTheCheck_ButNoDocumentIsAClearError()
        {
            BuildCleanModel();
            R.Problem = "The document is read-only.";
            R.ProblemOnlyForWrite = true;
            _h.Ok(CheckTools.CheckModel, "{}");

            R.ProblemOnlyForWrite = false;
            R.Problem = ToolErrors.NoDocument;
            Assert.Contains(ToolErrors.NoDocument, _h.Fail(CheckTools.CheckModel, "{}"));
        }

        // ---------------- Đủ bốn loại lỗi ----------------

        [Fact]
        public void ModelWithEveryError_ReportsEachKind_WithIdsLevelLocationDescriptionAndFix()
        {
            Dictionary<string, long> ids = BuildModelWithEveryError();
            JsonValue result = _h.Ok(CheckTools.CheckModel, "{}");

            JsonValue gap = result[CheckTools.WallGaps]["findings"].Items.Single();
            Assert.Equal(new[] { ids["gapWall"], ids["gapOther"] }, gap["element_ids"].Items.Select(i => i.AsInt64!.Value));
            Assert.Equal("Level 1", gap["level"].AsString);
            Assert.Equal(20, gap["gap_mm"].AsDouble);
            Assert.Equal(20000, gap["location"]["x_mm"].AsDouble);
            Assert.Equal(20020, gap["close_at"]["x_mm"].AsDouble);
            Assert.Contains("May be intentional", gap["description"].AsString);
            Assert.Contains("create_walls", gap["fix"].AsString);

            JsonValue duplicate = result[CheckTools.Duplicates]["findings"].Items.Single();
            Assert.Equal(new[] { ids["column1"], ids["column2"] }, duplicate["element_ids"].Items.Select(i => i.AsInt64!.Value));
            Assert.Equal(CheckTools.SourceSamePlace, duplicate["source"].AsString);
            Assert.Equal("delete_elements [" + ids["column2"] + "] (keeps " + ids["column1"] + ").", duplicate["fix"].AsString);
            Assert.Equal(30000, duplicate["location"]["x_mm"].AsDouble);

            JsonValue door = result[CheckTools.DoorsWithoutWall]["findings"].Items.Single();
            Assert.Equal(ids["orphanDoor"], door["element_ids"][0].AsInt64);
            Assert.Equal("none", door["host"].AsString);
            Assert.Contains("no host wall", door["description"].AsString);
            Assert.Contains("place_door_window", door["fix"].AsString);

            List<JsonValue> rooms = result[CheckTools.RoomsNotEnclosed]["findings"].Items.ToList();
            Assert.Equal(new[] { ids["openRoom"], ids["unplacedRoom"] }, rooms.Select(r => r["element_ids"][0].AsInt64!.Value));
            Assert.Equal(CheckTools.StatusNotEnclosed, rooms[0]["status"].AsString);
            Assert.Equal(CheckTools.StatusNotPlaced, rooms[1]["status"].AsString);
            Assert.False(rooms[1]["location"].HasValue);

            Assert.Equal(5, result["total_findings"].AsInt64);
            Assert.True(result.ToJson().Length < ToolLimits.MaxResultChars);
        }

        [Fact]
        public void ChecksParameter_RunsOnlyTheNamedChecks_InTheFixedOrder_EachOnce()
        {
            BuildModelWithEveryError();
            JsonValue result = _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"rooms_not_enclosed\",\"wall_gaps\",\"rooms_not_enclosed\"]}");
            Assert.Equal(new[] { CheckTools.WallGaps, CheckTools.RoomsNotEnclosed }, result["checks"].Items.Select(i => i.AsString));
            Assert.False(result[CheckTools.Duplicates].HasValue);
            Assert.False(result[CheckTools.DoorsWithoutWall].HasValue);
            Assert.Equal(3, result["total_findings"].AsInt64);
            Assert.False(result["checked"]["elements"].HasValue);
        }

        // ---------------- Tường hở: ngưỡng đúng biên ----------------

        [Theory]
        [InlineData(0.5, false)]
        [InlineData(1, false)]
        [InlineData(1.5, true)]
        [InlineData(20, true)]
        [InlineData(99.9, true)]
        [InlineData(100, true)]
        [InlineData(100.1, false)]
        [InlineData(100.5, false)]
        [InlineData(500, false)]
        public void WallGap_EndToEnd_IsReportedOnlyInsideToleranceToWallGapMax(double gapMm, bool reported)
        {
            // Hai tường thẳng hàng, đầu nhìn nhau: khe đo giữa hai đầu.
            R.Nc5AddWall(new XY(0, 0), new XY(5000, 0));
            R.Nc5AddWall(new XY(5000 + gapMm, 0), new XY(9000, 0));
            JsonValue section = _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"wall_gaps\"]}")[CheckTools.WallGaps];
            Assert.Equal(reported ? 1 : 0, section["total"].AsInt64);
            if (reported)
            {
                Assert.Equal(gapMm, section["findings"][0]["gap_mm"].AsDouble!.Value, 1);
            }
        }

        [Theory]
        [InlineData(100, true)]
        [InlineData(100.5, false)]
        [InlineData(1, false)]
        [InlineData(2, true)]
        public void WallGap_ToTheSideOfAWall_IsMeasuredToItsFace_NotItsLocationLine(double gapMm, bool reported)
        {
            // Tường dọc dày 200 mm: mặt tường ở x = tim − 100. Đầu tường ngang cách mặt đó gapMm.
            FakeElement wall = R.Nc5AddWall(new XY(0, 0), new XY(5000, 0));
            FakeElement side = R.Nc5AddWall(new XY(5000 + 100 + gapMm, -3000), new XY(5000 + 100 + gapMm, 3000));
            JsonValue section = _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"wall_gaps\"]}")[CheckTools.WallGaps];
            Assert.Equal(reported ? 1 : 0, section["total"].AsInt64);
            if (reported)
            {
                JsonValue finding = section["findings"][0];
                Assert.Equal(new[] { wall.Id, side.Id }, finding["element_ids"].Items.Select(i => i.AsInt64!.Value));
                Assert.Equal(gapMm, finding["gap_mm"].AsDouble!.Value, 1);
            }
        }

        [Fact]
        public void FacingEnds_AreOneGap_NotTwo()
        {
            FakeElement a = R.Nc5AddWall(new XY(0, 0), new XY(5000, 0));
            R.Nc5AddWall(new XY(9000, 0), new XY(5050, 0)); // đầu cuối của tường thứ hai nhìn đầu cuối của tường thứ nhất
            JsonValue section = _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"wall_gaps\"]}")[CheckTools.WallGaps];
            Assert.Equal(1, section["total"].AsInt64);
            Assert.Equal(a.Id, section["findings"][0]["element_ids"][0].AsInt64);
            Assert.Equal(50, section["findings"][0]["gap_mm"].AsDouble);
        }

        [Fact]
        public void JoinedEnds_WallsThatCross_AndTouchingButNotJoinedEnds_AreNotGaps()
        {
            // Phòng kín: mọi đầu tường nối nhau.
            AddRectangle(0, 0, 6000, 4000);

            // Tường xuyên qua tường kia, đầu thừa 50 mm ra ngoài mặt tường (150 mm qua tim): không phải khe.
            R.Nc5AddWall(new XY(10000, 0), new XY(10000, 5000));
            R.Nc5AddWall(new XY(8000, 2000), new XY(10150, 2000)).Extra["nc5.joinDisallowed"] = true;

            // "Disallow Join" mà đầu chạm đúng tim tường kia: chạm, không hở.
            R.Nc5AddWall(new XY(14000, 0), new XY(14000, 5000));
            R.Nc5AddWall(new XY(12000, 2000), new XY(14000, 2000)).Extra["nc5.joinDisallowed"] = true;

            // Đầu tường tự do ở xa mọi tường (tường rào): không báo.
            R.Nc5AddWall(new XY(20000, 0), new XY(25000, 0));

            Assert.Equal(0, _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"wall_gaps\"]}")[CheckTools.WallGaps]["total"].AsInt64);
        }

        [Fact]
        public void WallGaps_CompareOnlyWallsOnTheSameLevel()
        {
            R.Nc5AddWall(new XY(0, 0), new XY(5000, 0), levelId: 1);
            R.Nc5AddWall(new XY(5020, 0), new XY(9000, 0), levelId: 2);
            Assert.Equal(0, _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"wall_gaps\"]}")[CheckTools.WallGaps]["total"].AsInt64);
        }

        [Fact]
        public void CornerGap_IsReportedOnce_OnTheShortWall_WithTheCornerAsCloseAt()
        {
            // Góc chữ L: tường ngang tới đúng góc (0, 4000), tường dọc dừng ở 3 940 (hụt 60 mm). Hai đầu hở nhìn nhau: báo một lần, ở tường
            // dọc (dời riêng đầu nó tới góc là khép), dù tường ngang có id nhỏ hơn.
            FakeElement north = R.Nc5AddWall(new XY(6000, 4000), new XY(0, 4000));
            FakeElement west = R.Nc5AddWall(new XY(0, 3940), new XY(0, 0));
            JsonValue section = _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"wall_gaps\"]}")[CheckTools.WallGaps];
            JsonValue finding = section["findings"].Items.Single();
            Assert.Equal(new[] { west.Id, north.Id }, finding["element_ids"].Items.Select(i => i.AsInt64!.Value));
            Assert.Equal(60, finding["gap_mm"].AsDouble);
            Assert.Equal(0, finding["close_at"]["x_mm"].AsDouble);
            Assert.Equal(4000, finding["close_at"]["y_mm"].AsDouble);

            // Góc L hụt 20 mm theo phương ngang: báo ở tường ngang, close_at là góc trên đường tim tường dọc.
            FakeElement south = R.Nc5AddWall(new XY(20000, 0), new XY(25980, 0));
            R.Nc5AddWall(new XY(26000, 0), new XY(26000, 4000));
            JsonValue l = _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"wall_gaps\"]}")[CheckTools.WallGaps]["findings"].Items.Single(f => f["element_ids"][0].AsInt64 == south.Id);
            Assert.Equal(20, l["gap_mm"].AsDouble);
            Assert.Equal(26000, l["close_at"]["x_mm"].AsDouble);
            Assert.Equal(0, l["close_at"]["y_mm"].AsDouble);
        }

        [Fact]
        public void WallThatPokesPastACornerWithinTheOtherWallsThickness_IsNotAGap()
        {
            // Tường dọc thò quá góc 60 mm (vẫn trong bề dày tường ngang); đầu tường ngang nằm trên tường dọc: hai tường đã gặp nhau.
            R.Nc5AddWall(new XY(6000, 4000), new XY(0, 4000));
            R.Nc5AddWall(new XY(0, 4060), new XY(0, 0));
            Assert.Equal(0, _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"wall_gaps\"]}")[CheckTools.WallGaps]["total"].AsInt64);
        }

        // ---------------- Phần tử trùng ----------------

        [Fact]
        public void Duplicates_ThreeColumnsAtOnePlace_AreOneFinding_KeepingTheLowestId()
        {
            long a = R.Nc5AddPoint("Structural Columns", "C: 300", new XY(1000, 1000), 3001).Id;
            long b = R.Nc5AddPoint("Structural Columns", "C: 300", new XY(1000.5, 1000), 3001).Id;
            long c = R.Nc5AddPoint("Structural Columns", "C: 300", new XY(1000, 999.4), 3001).Id;
            R.Nc5AddPoint("Structural Columns", "C: 300", new XY(1001.5, 1000), 3001); // cách b đúng 1 mm: không trùng (dưới 1 mm mới trùng)
            R.Nc5AddPoint("Structural Columns", "C: 450", new XY(1000, 1000), 3002); // khác loại
            R.Nc5AddPoint("Structural Columns", "C: 300", new XY(1000, 1000), 3001, levelId: 2); // khác tầng

            JsonValue section = _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"duplicates\"]}")[CheckTools.Duplicates];
            JsonValue finding = section["findings"].Items.Single();
            Assert.Equal(new[] { a, b, c }, finding["element_ids"].Items.Select(i => i.AsInt64!.Value));
            Assert.Equal("delete_elements [" + b + "," + c + "] (keeps " + a + ").", finding["fix"].AsString);
            Assert.Contains("3 Structural Columns", finding["description"].AsString);
        }

        [Fact]
        public void Duplicates_WallsOnTheSameLine_EitherDirection_AreDuplicates_ButOverlappingDifferentWallsAreNot()
        {
            long a = R.Nc5AddWall(new XY(0, 0), new XY(5000, 0)).Id;
            long b = R.Nc5AddWall(new XY(5000, 0), new XY(0, 0)).Id;
            R.Nc5AddWall(new XY(0, 3000), new XY(5000, 3000));
            R.Nc5AddWall(new XY(0, 3000), new XY(4000, 3000)); // chồng một phần: không phải trùng

            JsonValue finding = _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"duplicates\"]}")[CheckTools.Duplicates]["findings"].Items.Single();
            Assert.Equal(new[] { a, b }, finding["element_ids"].Items.Select(i => i.AsInt64!.Value));
            Assert.Equal(2500, finding["location"]["x_mm"].AsDouble);
        }

        [Fact]
        public void Duplicates_RevitWarnings_AreMerged_WithTheOwnCheck()
        {
            long a = R.Nc5AddPoint("Furniture", "Table: 1", new XY(0, 0), 6001).Id;
            long b = R.Nc5AddPoint("Furniture", "Table: 1", new XY(0, 0), 6001).Id;
            long c = R.Nc5AddPoint("Furniture", "Table: 2", new XY(5000, 0), 6002).Id;
            long d = R.Nc5AddPoint("Furniture", "Table: 3", new XY(5000, 0), 6003).Id;
            const string text = "There are identical instances in the same place. This will result in double counting in schedules.";
            R.Nc5Warnings.Add(new Nc5Warning(Nc5WarningKind.DuplicateInstances, new[] { a, b }, text));
            R.Nc5Warnings.Add(new Nc5Warning(Nc5WarningKind.DuplicateInstances, new[] { c, d }, text));
            R.Nc5Warnings.Add(new Nc5Warning(Nc5WarningKind.DuplicateInstances, new[] { 999999L, c }, text)); // phần tử đã xoá: bỏ

            List<JsonValue> findings = _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"duplicates\"]}")[CheckTools.Duplicates]["findings"].Items.ToList();
            Assert.Equal(2, findings.Count);
            Assert.Equal(CheckTools.SourceBoth, findings[0]["source"].AsString);
            Assert.Equal(new[] { c, d }, findings[1]["element_ids"].Items.Select(i => i.AsInt64!.Value));
            Assert.Equal(CheckTools.SourceRevitWarning, findings[1]["source"].AsString);
            Assert.Equal("Revit warning: " + text, findings[1]["description"].AsString);
        }

        // ---------------- Cửa không trên tường ----------------

        [Fact]
        public void DoorsAndWindows_WithoutAWallHost_AreReported_SkylightsSaySoMayBeIntentional()
        {
            FakeElement wall = R.Nc5AddWall(new XY(0, 0), new XY(5000, 0));
            R.Nc5AddPoint("Doors", "M_Single-Flush: 0915 x 2134mm", new XY(1000, 0), 4001, hostId: wall.Id);
            FakeElement roof = R.AddElement("Roofs", "Basic Roof: Generic - 400mm", 1);
            roof.InListElements = false;
            long skylight = R.Nc5AddPoint("Windows", "M_Skylight: 600 x 600", new XY(2000, 2000), 5001, hostId: roof.Id).Id;
            long loose = R.Nc5AddPoint("Doors", "M_Single-Flush: 0915 x 2134mm", new XY(3000, 0), 4001).Id;

            JsonValue section = _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"doors_without_wall\"]}")[CheckTools.DoorsWithoutWall];
            Assert.Equal(2, section["total"].AsInt64);
            JsonValue window = section["findings"].Items.Single(f => f["element_ids"][0].AsInt64 == skylight);
            Assert.Equal("Roofs " + roof.Id, window["host"].AsString);
            Assert.Contains("May be intentional", window["description"].AsString);
            JsonValue door = section["findings"].Items.Single(f => f["element_ids"][0].AsInt64 == loose);
            Assert.Equal("Doors", door["category"].AsString);
            Assert.DoesNotContain("intentional", door["description"].AsString);
        }

        // ---------------- Phòng ----------------

        [Fact]
        public void Rooms_EnclosedAreFine_OpenUnplacedAndRevitWarnedAreReported()
        {
            AddRectangle(0, 0, 6000, 4000);
            long ok = R.Nc1AddRoom(1, new XY(3000, 2000), "Ngủ", "101").Id;
            long warned = R.Nc1AddRoom(1, new XY(3000, 1000), "Ngủ 2", "102").Id; // trong vùng kín nhưng Revit cảnh báo
            long open = R.Nc1AddRoom(1, new XY(20000, 2000), "Hở", "103").Id;
            long unplaced = R.Nc1AddRoom(1, new XY(0, 0), "Chưa đặt", "104", placed: false).Id;
            R.Nc5Warnings.Add(new Nc5Warning(Nc5WarningKind.RoomNotEnclosed, new[] { warned }, "Room is not in a properly enclosed region"));

            JsonValue section = _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"rooms_not_enclosed\"]}")[CheckTools.RoomsNotEnclosed];
            List<JsonValue> findings = section["findings"].Items.ToList();
            Assert.Equal(new[] { warned, open, unplaced }, findings.Select(f => f["element_ids"][0].AsInt64!.Value));
            Assert.DoesNotContain(findings, f => f["element_ids"][0].AsInt64 == ok);
            Assert.Contains("(Revit warning)", findings[0]["description"].AsString);
            Assert.Contains("(area 0)", findings[1]["description"].AsString);
            Assert.Equal("103", findings[1]["number"].AsString);
            Assert.Contains("not placed", findings[2]["description"].AsString);
        }

        // ---------------- Lọc theo tầng ----------------

        [Fact]
        public void LevelFilter_ChecksOnlyThatLevel_AndUnknownLevelsGetAHint()
        {
            BuildModelWithEveryError();
            R.Nc5AddWall(new XY(0, 50000), new XY(5000, 50000), levelId: 2);
            R.Nc5AddWall(new XY(5030, 50000), new XY(9000, 50000), levelId: 2);
            R.Nc5AddPoint("Doors", "M_Single-Flush: 0915 x 2134mm", new XY(0, 60000), 4001, levelId: 2);

            JsonValue all = _h.Ok(CheckTools.CheckModel, "{}");
            Assert.Equal(2, all[CheckTools.WallGaps]["total"].AsInt64);
            Assert.Equal("Level 1", all[CheckTools.WallGaps]["findings"][0]["level"].AsString);
            Assert.Equal("Level 2", all[CheckTools.WallGaps]["findings"][1]["level"].AsString);

            JsonValue two = _h.Ok(CheckTools.CheckModel, "{\"level\":\"level 2\"}");
            Assert.Equal("Level 2", two["level"].AsString);
            Assert.Equal(1, two[CheckTools.WallGaps]["total"].AsInt64);
            Assert.Equal(1, two[CheckTools.DoorsWithoutWall]["total"].AsInt64);
            Assert.Equal(0, two[CheckTools.Duplicates]["total"].AsInt64);
            Assert.Equal(0, two[CheckTools.RoomsNotEnclosed]["total"].AsInt64);
            Assert.Equal(2, two["checked"]["walls"].AsInt64);

            string error = _h.Fail(CheckTools.CheckModel, "{\"level\":\"Tầng 9\"}");
            Assert.Contains("Level 1", error);
            Assert.Contains("list_levels", error);
        }

        // ---------------- Cắt số dòng, vẫn báo tổng ----------------

        [Fact]
        public void Limit_CutsTheList_ButTotalsCountEverything()
        {
            for (int i = 0; i < 7; i++)
            {
                R.Nc5AddPoint("Furniture", "Chair: 1", new XY(i * 1000, 0), 6001);
                R.Nc5AddPoint("Furniture", "Chair: 1", new XY(i * 1000, 0), 6001);
            }

            JsonValue section = _h.Ok(CheckTools.CheckModel, "{\"checks\":[\"duplicates\"],\"limit\":3}")[CheckTools.Duplicates];
            Assert.Equal(7, section["total"].AsInt64);
            Assert.Equal(3, section["listed"].AsInt64);
            Assert.Equal(3, section["findings"].Count);
            Assert.StartsWith("4 more not listed", section["note"].AsString);
        }

        [Fact]
        public void HugeNumbersOfFindings_StayUnderTheResultSize_AndAtMostTheLimitPerCheck()
        {
            // 300 khe tường, 300 chỗ trùng, 300 cửa không chủ, 300 phòng chưa đặt trên một tầng.
            for (int i = 0; i < 300; i++)
            {
                double y = i * 1000;
                R.Nc5AddWall(new XY(0, y), new XY(4000, y));
                R.Nc5AddWall(new XY(4050, y), new XY(8000, y));
                R.Nc5AddPoint("Furniture", "Chair: 1", new XY(20000, y), 6001);
                R.Nc5AddPoint("Furniture", "Chair: 1", new XY(20000, y), 6001);
                R.Nc5AddPoint("Doors", "M_Single-Flush: 0915 x 2134mm", new XY(30000, y), 4001);
                R.Nc1AddRoom(1, new XY(40000, y), "Room with a rather long name number " + i, "R" + i, placed: false);
            }

            McpToolResult call = _h.Call(CheckTools.CheckModel, "{}");
            Assert.False(call.IsError, call.Text);
            Assert.True(call.Text.Length < ToolLimits.MaxResultChars, "kết quả dài " + call.Text.Length);
            JsonValue result = JsonParser.Parse(call.Text);
            Assert.Equal(1200, result["total_findings"].AsInt64);
            foreach (string check in CheckTools.AllChecks)
            {
                Assert.Equal(300, result[check]["total"].AsInt64);
                long listed = result[check]["listed"].AsInt64!.Value;
                Assert.InRange(listed, 1, ToolLimits.MaxFindingsPerCheck);
                Assert.Contains("more not listed", result[check]["note"].AsString);
            }
        }

        // ---------------- Tham số sai, thử lách ----------------

        [Theory]
        [InlineData("{\"checks\":[\"walls\"]}", "checks[0]")]
        [InlineData("{\"checks\":[]}", "checks")]
        [InlineData("{\"limit\":0}", "limit")]
        [InlineData("{\"limit\":101}", "limit")]
        [InlineData("{\"limit\":2.5}", "limit")]
        [InlineData("{\"fix\":true}", "fix")]
        [InlineData("{\"auto_fix\":true}", "auto_fix")]
        [InlineData("{\"level\":\"\"}", "level")]
        public void BadArguments_AreRefused_WithThePathNamed(string arguments, string path)
        {
            Assert.Contains(path, _h.Fail(CheckTools.CheckModel, arguments));
        }

        [Fact]
        public void TheGroupHasNoWriteTool_AndTheCheckCodeNeverWrites()
        {
            Assert.All(ToolGroups.All.Single(g => g.Name == "nc5-check").Tools, t => Assert.False(t.Create().Writes));
            string code = System.Text.RegularExpressions.Regex.Replace(
                System.IO.File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools.Core", "Groups", "CheckTools.cs")), @"//.*|///.*", string.Empty);
            Assert.DoesNotContain("context.Write", code);
            Assert.DoesNotContain(".Write(", code);
            Assert.DoesNotContain("WriteIntent", code);
            Assert.DoesNotContain("RunWrite", code);
        }

        // ---------------- Dựng mô hình ----------------

        private void AddRectangle(double x0, double y0, double x1, double y1, long levelId = 1)
        {
            R.Nc5AddWall(new XY(x0, y0), new XY(x1, y0), levelId);
            R.Nc5AddWall(new XY(x1, y0), new XY(x1, y1), levelId);
            R.Nc5AddWall(new XY(x1, y1), new XY(x0, y1), levelId);
            R.Nc5AddWall(new XY(x0, y1), new XY(x0, y0), levelId);
        }

        /// <summary>Mô hình sạch: hai phòng kín (một vách ngăn chữ T), một cửa đi, một cửa sổ trên tường, cột ở bốn góc.</summary>
        private void BuildCleanModel()
        {
            AddRectangle(0, 0, 8000, 5000);
            FakeElement partition = R.Nc5AddWall(new XY(4000, 0), new XY(4000, 5000));
            R.Nc5AddPoint("Doors", "M_Single-Flush: 0915 x 2134mm", new XY(4000, 2500), 4001, hostId: partition.Id);
            FakeElement south = R.Elements.First(e => e.Category == "Walls");
            R.Nc5AddPoint("Windows", "M_Fixed: 0915 x 1220mm", new XY(2000, 0), 5001, hostId: south.Id);
            foreach (XY corner in new[] { new XY(0, 0), new XY(8000, 0), new XY(8000, 5000), new XY(0, 5000) })
            {
                R.Nc5AddPoint("Structural Columns", "M_Concrete-Rectangular-Column: 300 x 450mm", corner, 3001);
            }

            R.Nc1AddRoom(1, new XY(2000, 2500), "Khách", "101");
            R.Nc1AddRoom(1, new XY(6000, 2500), "Ngủ", "102");

            // Hai tường cách nhau 5 m (xa hơn ngưỡng) và tường rào tự do: không phải khe.
            R.Nc5AddWall(new XY(13000, 0), new XY(18000, 0));
        }

        /// <summary>Mô hình có đủ bốn loại lỗi trên Level 1; trả id các phần tử lỗi theo tên.</summary>
        private Dictionary<string, long> BuildModelWithEveryError()
        {
            BuildCleanModel();
            var ids = new Dictionary<string, long>(StringComparer.Ordinal)
            {
                ["gapWall"] = R.Nc5AddWall(new XY(15000, 3000), new XY(20000, 3000)).Id,
            };
            FakeElement other = R.Nc5AddWall(new XY(20020, 3000), new XY(25000, 3000));
            other.Extra["nc5.joinDisallowed"] = true;
            ids["gapOther"] = other.Id;

            // gapWall: đầu (20000, 3000) hở 20 mm tới đầu tường kia. Đầu (15000, 3000) của nó tự do, xa mọi tường.
            ids["column1"] = R.Nc5AddPoint("Structural Columns", "M_Concrete-Rectangular-Column: 300 x 450mm", new XY(30000, 0), 3001).Id;
            ids["column2"] = R.Nc5AddPoint("Structural Columns", "M_Concrete-Rectangular-Column: 300 x 450mm", new XY(30000, 0), 3001).Id;
            ids["orphanDoor"] = R.Nc5AddPoint("Doors", "M_Single-Flush: 0915 x 2134mm", new XY(35000, 0), 4001).Id;
            ids["openRoom"] = R.Nc1AddRoom(1, new XY(40000, 0), "Hở", "201").Id;
            ids["unplacedRoom"] = R.Nc1AddRoom(1, new XY(0, 0), "Chưa đặt", "202", placed: false).Id;
            return ids;
        }
    }
}
