using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Json;
using AIchatREVIT.Tests.Agent;
using AIchatREVIT.Tests.Projects;
using AIchatREVIT.Tests.Tools.Lv1Rs;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.FbDungThu
{
    /// <summary>Test độc lập lượt sửa lỗi dùng thử (nhóm A: S4, S5, S8, S9, S10, S12): bài thử phá.</summary>
    public sealed class KiemATests : IDisposable
    {
        private readonly ToolHarness _h = new ToolHarness();
        private readonly TempDirectory _temp = new TempDirectory();

        private FakeRevit R => _h.Revit;

        public void Dispose()
        {
            _h.Dispose();
            _temp.Dispose();
        }

        // ----- S8 -----

        [Fact]
        public void S8_ADeleteStepMixingAKnownIdAndAReference_IsRefusedBeforeTheCreationCard()
        {
            FakeElement wall = R.AddWall(new XY(0, 0), new XY(4000, 0));
            FakeElement mullion = R.AddElement("Curtain Wall Mullions", "Mullion", 1);
            mullion.HostId = wall.Id;
            mullion.Extra[FakeRevit.FbUndeletableKey] = true;
            string before = R.Fingerprint();
            string points = string.Join(",", Enumerable.Range(0, 60).Select(i => "{\"x_mm\":" + (i * 1000) + ",\"y_mm\":9000}"));
            string columns = "{\"tool\":\"place_columns\",\"as\":\"c\",\"args\":{\"level\":\"Level 1\",\"column_type\":\"300 x 450mm\",\"points\":[" + points + "]}}";
            string delete = "{\"tool\":\"delete_elements\",\"args\":{\"element_ids\":[\"$c.ids[0]\"," + mullion.Id + "]}}";

            string error = _h.Fail(RunStepsTools.RunSteps, RunStepsTests.Steps(columns, delete));

            Assert.Contains("cannot be deleted on their own", error);
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Equal(before, R.Fingerprint());
        }

        [Fact]
        public void S8_TheSameLockedIdTwice_OrInPreview_AsksNothing_AndDeletesNothing()
        {
            FakeElement mullion = R.AddElement("Curtain Wall Mullions", "Mullion", 1);
            mullion.Extra[FakeRevit.FbUndeletableKey] = true;
            string before = R.Fingerprint();

            _h.Fail(ToolNames.DeleteElements, "{\"element_ids\":[" + mullion.Id + "," + mullion.Id + "]}");

            Assert.Empty(_h.Confirmation.Asked);
            Assert.Equal(before, R.Fingerprint());
            Assert.Empty(R.Committed);
        }

        [Fact]
        public void S8_ALaterLockedDelete_MeansTheEarlierGoodDeleteIsNotEvenAsked()
        {
            FakeElement free = R.AddWall(new XY(0, 3000), new XY(6000, 3000));
            FakeElement mullion = R.AddElement("Curtain Wall Mullions", "Mullion", 1);
            mullion.Extra[FakeRevit.FbUndeletableKey] = true;
            string before = R.Fingerprint();

            string error = _h.Fail(RunStepsTools.RunSteps, "{\"steps\":[{\"tool\":\"delete_elements\",\"args\":{\"element_ids\":[" + free.Id + "]}},"
                + "{\"tool\":\"delete_elements\",\"args\":{\"element_ids\":[" + mullion.Id + "]}}]}");

            Assert.StartsWith("Step 2 (delete_elements)", error);
            Assert.Empty(_h.Confirmation.Asked);
            Assert.Equal(before, R.Fingerprint());
        }

        // ----- S10 -----

        [Fact]
        public void S10_ARailingTypeTogetherWithRailingsFalse_StillGivesNoRailings()
        {
            R.Nc2RailingsPerStairs = 2;
            JsonValue done = _h.Ok(StairsTools.CreateStairs,
                "{\"base_level\":\"Level 1\",\"top_level\":\"Level 2\",\"start\":[2000,3000],\"direction_deg\":90,\"railings\":false,\"railing_type\":\"Guardrail - Pipe\"}");

            Assert.Equal(0, done["railings"].AsInt64);
            Assert.Empty(R.ElementsOf("Railings"));
        }

        /// <summary>Lớp Revit không chạy ở đây: việc gỡ lan can không phải việc "bắt buộc" (hỏng thì giữ cầu thang), và câu báo không nói "cả lệnh đã hoàn tác".</summary>
        [Fact]
        public void S10_AFailedRemoval_KeepsTheStairs_AndDoesNotClaimTheCommandWasRolledBack()
        {
            string code = StaticSources.Of("AIchatREVIT.Tools").Single(f => f.Rel.EndsWith("/RevitWriter.Lv1L1.cs", StringComparison.Ordinal)).Code;
            Assert.Contains("() => result.RailingsRemoved = RemoveOwnRailings(stairsId, railingsBefore));", code);
            Assert.Matches(@"try\s*\{\s*Delete\(own\);\s*\}\s*catch \(ToolException ex\)", code);
        }

        // ----- S9 -----

        private void TwoBoxes()
        {
            foreach (double x in new double[] { 0, 10000 })
            {
                R.AddWall(new XY(x, 0), new XY(x + 4000, 0));
                R.AddWall(new XY(x + 4000, 0), new XY(x + 4000, 4000));
                R.AddWall(new XY(x + 4000, 4000), new XY(x, 4000));
                R.AddWall(new XY(x, 4000), new XY(x, 0));
            }
        }

        private const string Auto = "{\"level\":\"Level 1\",\"auto\":true}";

        [Fact]
        public void S9_AFailureAfterRemovingAndRenumbering_LeavesTheModelAsItWas()
        {
            TwoBoxes();
            R.Nc1AddRoom(1, new XY(100000, 100000), "Hở", "90");
            R.Lv1L2AutoMakesOpenRoom = true;
            R.FbOpenRoomFirst = true;
            R.Lv1L2CountBias = -1; // khai ít hơn số phòng làm ra: luật "tạo thừa" huỷ SAU khi đã xoá và đánh số
            string before = R.Fingerprint();

            string error = _h.Fail(RoomTools.CreateRooms, Auto);

            Assert.Contains("plan", error, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(before, R.Fingerprint());
            Assert.Empty(R.Committed);
        }

        [Fact]
        public void S9_Undo_GivesBackExactlyTheModelBefore_AndOldRoomsStay()
        {
            TwoBoxes();
            FakeElement old = R.Nc1AddRoom(1, new XY(100000, 100000), "Hở", "90");
            R.Lv1L2AutoMakesOpenRoom = true;
            R.Lv1L2CountBias = 1;
            string before = R.Fingerprint();

            _h.Ok(RoomTools.CreateRooms, Auto);

            Assert.NotNull(R.Find(old.Id));
            R.Undo();
            Assert.Equal(before, R.Fingerprint());
        }

        [Fact]
        public void S9_InRunSteps_LaterStepsSeeOnlyTheKeptRooms()
        {
            TwoBoxes();
            R.Lv1L2AutoMakesOpenRoom = true;
            R.FbOpenRoomFirst = true;
            R.Lv1L2CountBias = 1;
            string rooms = "{\"tool\":\"create_rooms\",\"as\":\"r\",\"args\":" + Auto + "}";
            string delete = "{\"tool\":\"delete_elements\",\"args\":{\"element_ids\":\"$r.ids\"}}";

            _h.Ok(RunStepsTools.RunSteps, RunStepsTests.Steps(rooms, delete));

            Assert.Empty(R.ElementsOf("Rooms"));
            WriteIntent asked = Assert.Single(_h.Confirmation.Asked);
            Assert.Equal(2, asked.ElementCount);
        }

        // ----- S5 -----

        /// <summary>Thẻ sửa được đồng ý rồi thẻ kế hoạch hụt: bộ đếm cộng dồn không bao giờ thấp hơn trước lệnh.</summary>
        [Fact]
        public void S5_NoMixOfEditsAndAMissedPlanCardLowersTheTurnCounter()
        {
            foreach (int earlier in new[] { 0, 1, 20, 49, 50 })
            {
                foreach (int edited in new[] { 0, 1, 10, 30, 50, 51, 200 })
                {
                    foreach (bool destructive in new[] { false, true })
                    {
                        var confirmation = new FakeConfirmation();
                        var gate = new SafetyPolicyGate(confirmation);
                        if (earlier > 0)
                        {
                            Assert.True(gate.Review(new WriteIntent(ToolNames.CreateWalls, earlier, false, "a")).Allowed);
                        }

                        // Thẻ phần sửa: đồng ý. Thẻ kế hoạch: không hiện được.
                        confirmation.OnAsk = () =>
                        {
                            bool planCard = confirmation.Asked.Last().Plan != null;
                            confirmation.Answer = !planCard;
                            if (planCard)
                            {
                                CardTrace.Record(CardEnd.PaneNotShown);
                            }
                        };
                        CreationPlan plan = CreationPlan.Create(new[] { new KeyValuePair<string, int>("tường", 60) });

                        SafetyDecision decision = gate.Review(WriteIntent.ForCreationPlan("create_room_layout", plan, edited, destructive, "Dựng."));

                        Assert.False(decision.Allowed);
                        Assert.True(decision.CardNotAsked);
                        Assert.Equal(earlier, gate.UnconfirmedInTurn);
                    }
                }
            }
        }

        private sealed class Surface : IApprovalSurface
        {
            public Func<Task<ApprovalResponse>> Answer = () => Task.FromResult(new ApprovalResponse(1, false));

            public Task<ApprovalResponse>? Present(ApprovalRequest request, CancellationToken cancel) => Answer();
        }

        /// <summary>Một lệnh chen vào lúc thẻ đang mở (bơm tin nhắn) không làm câu "Không" của khách thành "chưa hỏi được".</summary>
        [Fact]
        public void S5_ANestedAskWhileTheCardIsOpen_DoesNotTurnTheOuterNoIntoNotAsked()
        {
            var surface = new Surface();
            var broker = new ApprovalBroker(TimeSpan.FromSeconds(30));
            broker.Attach(surface, () => true);
            var gate = new SafetyPolicyGate(broker);
            SafetyDecision inner = null!;
            surface.Answer = () =>
            {
                inner = gate.Review(new WriteIntent(ToolNames.DeleteElements, 1, true, "trong"));
                return Task.FromResult(new ApprovalResponse(1, false));
            };

            SafetyDecision outer = gate.Review(new WriteIntent(ToolNames.DeleteElements, 1, true, "ngoài"));

            Assert.False(inner.Allowed);
            Assert.True(inner.CardNotAsked);
            Assert.False(outer.Allowed);
            Assert.True(outer.DeclinedByUser);
            Assert.False(outer.CardNotAsked);
        }

        /// <summary>Hụt, rồi một lần hỏi được (khách trả lời), rồi hụt lại: là lần hụt đầu mới, được thử lại một lần.</summary>
        [Fact]
        public void S5_AnAnsweredCardBetweenTwoMisses_StartsTheCountAgain()
        {
            var confirmation = new FakeConfirmation { Answer = false };
            var gate = new SafetyPolicyGate(confirmation);
            var intent = new WriteIntent(ToolNames.DeleteElements, 1, true, "Xoá.");
            confirmation.OnAsk = () => CardTrace.Record(CardEnd.PaneNotShown);
            Assert.Equal(CardMissTexts.MayRetryOnce, gate.Review(intent).Reason);
            confirmation.OnAsk = () => CardTrace.Record(CardEnd.ButtonNo);
            Assert.True(gate.Review(intent).DeclinedByUser);
            confirmation.OnAsk = () => CardTrace.Record(CardEnd.PaneNotShown);

            Assert.Equal(CardMissTexts.MayRetryOnce, gate.Review(intent).Reason);
        }

        /// <summary>Lớp Revit không chạy ở đây: giữ bằng đọc mã đúng chiều của hai điều kiện.</summary>
        [Fact]
        public void RevitLayer_KeepsTheDirectionOfTheTwoSafetyChecks()
        {
            var files = StaticSources.Of("AIchatREVIT.Tools").ToList();
            string count = files.Single(f => f.Rel.EndsWith("/RevitBackend.Lv1At.cs", StringComparison.Ordinal)).Code;
            Assert.Matches(@"CategoryType == CategoryType\.Model\s*&& !PlanCount\.IsSketchHelper\(", count);
            string railings = files.Single(f => f.Rel.EndsWith("/RevitWriter.Lv1L1.cs", StringComparison.Ordinal)).Code;
            Assert.Matches(@"if \(_doc\.GetElement\(stairsId\) == null \|\| before\.Any\(id => _doc\.GetElement\(RevitCompat\.ToId\(id\)\) == null\)\)\s*\{\s*throw new ToolException", railings);
        }

        // ----- S12 -----

        private sealed class OutsideArgumentException : Exception
        {
            public OutsideArgumentException(string paramName)
                : base("x") => ParamName = paramName;

            public string ParamName { get; }
        }

        private static Exception Thrown(Exception error)
        {
            try
            {
                throw error;
            }
            catch (Exception ex)
            {
                return ex;
            }
        }

        [Theory]
        [InlineData("NhaKhachBinh.rvt")]
        [InlineData("a.nguyen.example.com")]
        [InlineData("Nha khach Binh")]
        [InlineData("C:\\Users\\A")]
        public void S12_AParameterNameThatLooksLikeAFileOrPathIsNotWritten(string name)
        {
            var log = new ErrorLogFile(_temp.Path);
            log.Capture("create_walls", Thrown(new OutsideArgumentException(name)))!();
            log.Capture("create_walls", Thrown(new ArgumentException("x", name)))!();

            string text = File.ReadAllText(log.CurrentPath);
            Assert.DoesNotContain(name, text, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("| param ?", text);
        }

        private sealed class UnreadableArgumentError : ArgumentException
        {
            public override string ParamName => throw new InvalidOperationException("không đọc được");

            public override string Message => throw new InvalidOperationException("không đọc được");

            public override string StackTrace => throw new InvalidOperationException("không đọc được");

            public override System.Collections.IDictionary Data => throw new InvalidOperationException("không đọc được");
        }

        [Fact]
        public void S12_AnErrorThatCannotBeRead_IsStillDescribed_AndNeverThrows()
        {
            var log = new ErrorLogFile(_temp.Path);

            log.Capture("create_walls", Thrown(new UnreadableArgumentError()))!();

            Assert.Contains("UnreadableArgumentError", File.ReadAllText(log.CurrentPath));
        }

        [Fact]
        public void S12_TheWholeBlockGoesThroughTheRedactor_AndNothingIsWrittenIfItFails()
        {
            var log = new ErrorLogFile(_temp.Path, redact: text => text.Replace("InvalidOperationException", "[che]"));
            log.Capture("create_walls", Thrown(new InvalidOperationException("x")))!();
            Assert.Contains("System.[che]", File.ReadAllText(log.CurrentPath));

            using (var other = new TempDirectory())
            {
                var broken = new ErrorLogFile(other.Path, redact: text => throw new InvalidOperationException("x"));
                broken.Capture("create_walls", Thrown(new InvalidOperationException("x")))!();
                Assert.False(File.Exists(broken.CurrentPath));
            }

            string services = StaticSources.Of("AIchatREVIT.Addin").Single(f => f.Rel.EndsWith("/SafetyServices.cs", StringComparison.Ordinal)).Code;
            Assert.Contains("redact: SensitiveText.RedactKeepingLongNames", services);
        }

        [Fact]
        public void S12_TheRedactorForDiagnostics_HidesKeysAndEmail_ButKeepsLongCodeNames()
        {
            const string name = "Autodesk.Revit.Exceptions.ModificationOutsideTransactionException";
            string email = "a.nguyen" + "@" + "example.com";

            Assert.Equal(name, AIchatREVIT.Agent.SensitiveText.RedactKeepingLongNames(name));
            Assert.DoesNotContain(email, AIchatREVIT.Agent.SensitiveText.RedactKeepingLongNames("x " + email));
            Assert.Contains("[mã]", AIchatREVIT.Agent.SensitiveText.Redact(name)); // bộ che thường vẫn như cũ
        }

        [Fact]
        public void S12_ALongTokenAsParameterName_IsNotWritten()
        {
            string token = new string('a', 20) + new string('7', 20);
            var log = new ErrorLogFile(_temp.Path);

            log.Capture("create_walls", Thrown(new ArgumentException("x", token)))!();

            Assert.DoesNotContain(token, File.ReadAllText(log.CurrentPath));
        }

        [Fact]
        public void S12_ALockedFile_DoesNotThrow()
        {
            var log = new ErrorLogFile(_temp.Path);
            log.Capture("create_walls", Thrown(new InvalidOperationException("x")))!();
            using (new FileStream(log.CurrentPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                log.Capture("create_walls", Thrown(new InvalidOperationException("x")))!();
            }
        }

        [Fact]
        public void S12_VeryDeepAndVeryWideExceptions_AreBounded()
        {
            Exception deep = new InvalidOperationException("sâu");
            for (int i = 0; i < 5000; i++)
            {
                deep = new InvalidOperationException("x", deep);
            }

            var wide = new AggregateException(Enumerable.Range(0, 5000).Select(i => new InvalidOperationException("x")));
            var log = new ErrorLogFile(_temp.Path);
            log.Capture("create_walls", deep)!();
            log.Capture("create_walls", wide)!();

            Assert.True(new FileInfo(log.CurrentPath).Length < 16 * 1024);
        }
    }
}
