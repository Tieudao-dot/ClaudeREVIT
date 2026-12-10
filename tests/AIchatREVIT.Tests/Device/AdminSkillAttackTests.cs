using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AIchatREVIT.Chat.Device;
using AIchatREVIT.Device;
using AIchatREVIT.Json;
using AIchatREVIT.Mcp;
using AIchatREVIT.Skills;
using AIchatREVIT.Tests.Skills;
using Xunit;

namespace AIchatREVIT.Tests.Device
{
    /// <summary>Tạo lối tắt thư mục cho test phần D: Windows bắt buộc junction (mọi nền), Linux / Mac symlink.</summary>
    internal static class AdminSkillLinks
    {
        public static void MakeDirectoryLink(string link, string target)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                Assert.True(SkillHardeningTests.Mklink("/J", link, target), "mklink /J phải tạo được junction trên Windows");
                return;
            }

#if NET6_0_OR_GREATER
            Directory.CreateSymbolicLink(link, target);
#else
            throw new PlatformNotSupportedException("net48 chỉ chạy trên Windows");
#endif
        }
    }

    /// <summary>
    /// Bước test phần D (skill <c>Admin</c> gán theo máy), agent khác agent đã viết phần này: thử phá đồng bộ, phong bì
    /// <c>goiSkill</c>, thư mục <c>skills-admin\</c>, và chỗ nối với kho Skill vẽ. Thư mục tạm ngẫu nhiên, không gọi mạng.
    /// </summary>
    public class AdminSkillAttackTests
    {
        private static readonly string Nha = AdminSkillTestKit.Md("nha-pho", "Tường ngoài 220, tường trong 110.");
        private static readonly string Mai = AdminSkillTestKit.Md("mai-ton", "Mái tôn dốc 15 độ.");
        private static readonly SkillId NhaId = new SkillId(SkillLabel.Admin, "nha-pho");

        private static IReadOnlyList<AdminSkillInfo>? Manifest(string skillJson) =>
            AdminSkillFormat.ParseManifest(JsonParser.Parse("{\"skill\":" + skillJson + "}")["skill"]);

        private static string Content(string loai, string nonce, string may, string extra = "") =>
            "{\"v\":1,\"loai\":\"" + loai + "\",\"ketQua\":\"ok\",\"maLoi\":null,\"maMay\":\"" + DeviceTestKit.MachineCodeOfGuid
            + "\",\"nonce\":\"" + nonce + "\",\"lucMayChu\":\"2026-12-09T03:00:00Z\",\"may\":" + may + extra + "}";

        // ---------- Tên, mã băm: \z chứ không phải $ ----------

        [Fact]
        public void NamesAndHashes_WithATrailingNewline_AreRejected_LikeTheSkillLibraryAndTheServer()
        {
            // $ của .NET khớp cả trước "\n" cuối chuỗi; SkillNames.Check (kho Skill vẽ) và kiemTenSkill (máy chủ, JavaScript) thì
            // không. Hai bên phải cùng một luật.
            foreach (string name in new[] { "nha-pho\n", "a\n", "nha-pho\r\n", "\nnha-pho" })
            {
                Assert.False(AdminSkillNames.IsValid(name));
                Assert.Equal(SkillNames.Check(name) == null, AdminSkillNames.IsValid(name));
            }

            string sha = AdminSkillTestKit.Sha(Nha);
            IReadOnlyList<AdminSkillInfo> list = Manifest(AdminSkillTestKit.List(
                "{\"ten\":\"nha-pho\\n\",\"sha256\":\"" + sha + "\",\"byte\":10}",
                "{\"ten\":\"mai-ton\",\"sha256\":\"" + sha + "\\n\",\"byte\":10}",
                AdminSkillTestKit.Entry("ok", Nha)))!;
            Assert.Equal(new[] { "ok" }, list.Select(i => i.Name).ToArray());

            JsonValue package = JsonParser.Parse("[{\"ten\":\"nha-pho\\n\",\"sha256\":\"" + sha + "\",\"noiDung\":\"x\"},"
                + "{\"ten\":\"mai-ton\",\"sha256\":\"" + sha + "\\n\",\"noiDung\":\"x\"}]");
            Assert.Empty(AdminSkillFormat.ParsePackage(package));
            Assert.Empty(AdminSkillFormat.ParseNames(JsonParser.Parse("[\"nha-pho\\n\",\"../x\",\"..\",\"a/b\"]")));
        }

        // ---------- Giới hạn riêng của goiSkill không lọt sang việc khác ----------

        [Fact]
        public void TheLargerGoiSkillLimit_AppliesOnlyToGoiSkillAnswers()
        {
            using (var key = new TestKey())
            {
                string padding = ",\"thua\":\"" + new string('a', 100 * 1024) + "\"";
                string may = FakeDeviceServer.Active();

                // ~135 KB: quá 64 KB của trạng thái / kích hoạt / key, vẫn dưới 256 KB của goiSkill.
                foreach (string viec in new[] { DeviceRequest.Status, DeviceRequest.RequestActivation, DeviceRequest.EnterKey })
                {
                    string body = key.Envelope(Content(viec, "n1", may, padding));
                    Assert.InRange(body.Length, DeviceLimits.MaxResponseChars + 1, DeviceLimits.MaxSkillResponseChars - 1);
                    Assert.Equal(EnvelopeProblem.NotJson, EnvelopeReader.ReadResponse(body, key.PublicKey, DeviceTestKit.MachineCodeOfGuid, "n1", viec).Problem);
                }

                string skillBody = key.Envelope(Content(DeviceRequest.SkillPackage, "n1", "null", padding));
                Assert.True(EnvelopeReader.ReadResponse(skillBody, key.PublicKey, DeviceTestKit.MachineCodeOfGuid, "n1", DeviceRequest.SkillPackage).Ok);

                // Phong bì trạng thái lớn giả làm goiSkill (để lọt giới hạn lớn) thì vấp ở bước loại việc.
                string disguised = key.Envelope(Content(DeviceRequest.Status, "n1", may, padding));
                Assert.Equal(EnvelopeProblem.Replayed, EnvelopeReader.ReadResponse(disguised, key.PublicKey, DeviceTestKit.MachineCodeOfGuid, "n1", DeviceRequest.SkillPackage).Problem);

                // Đọc lại phong bì đã lưu và mã ngoại tuyến vẫn giữ giới hạn nhỏ.
                string content = key.Content(Content(DeviceRequest.Status, "n1", may, padding));
                Assert.Equal(EnvelopeProblem.BadShape, EnvelopeReader.ReadSaved(content, key.Sign(content), key.PublicKey, DeviceTestKit.MachineCodeOfGuid).Problem);

                // goiSkill quá 256 KB: bỏ.
                string huge = ",\"thua\":\"" + new string('a', 200 * 1024) + "\"";
                string tooBig = key.Envelope(Content(DeviceRequest.SkillPackage, "n1", "null", huge));
                Assert.True(tooBig.Length > DeviceLimits.MaxSkillResponseChars);
                Assert.Equal(EnvelopeProblem.NotJson, EnvelopeReader.ReadResponse(tooBig, key.PublicKey, DeviceTestKit.MachineCodeOfGuid, "n1", DeviceRequest.SkillPackage).Problem);
            }
        }

        [Fact]
        public async Task ReadSaved_NeverAcceptsAGoiSkillEnvelope_AndAGoiSkillAnswerNeverReplacesTheSavedList()
        {
            using (var key = new TestKey())
            {
                string list = AdminSkillTestKit.List(AdminSkillTestKit.Entry("la", Mai));
                foreach (string may in new[] { "null", FakeDeviceServer.Active(skill: list) })
                {
                    string content = key.Content(Content(DeviceRequest.SkillPackage, "n1", may));
                    Assert.False(EnvelopeReader.ReadSaved(content, key.Sign(content), key.PublicKey, DeviceTestKit.MachineCodeOfGuid).Ok);
                }
            }

            using (var rig = new AdminSkillRig())
            {
                rig.Assign(("nha-pho", Nha, false));
                // Máy chủ (hay kẻ chen giữa có khoá đúng) nhét "may" khác vào trả lời goiSkill: add-in không lưu nó.
                string other = FakeDeviceServer.Active(skill: AdminSkillTestKit.List(AdminSkillTestKit.Entry("mai-ton", Mai)));
                rig.Server.SkillTexts["mai-ton"] = Mai;
                rig.Server.Tamper = c => c["loai"].AsString == "goiSkill" ? JsonParser.Parse(c.ToJson().Replace("\"may\":null", "\"may\":" + other)) : c;
                Assert.Equal(DeviceActionOutcome.Done, (await rig.Rig.CheckAsync()).Outcome);
                Assert.Equal(new[] { "nha-pho" }, rig.Rig.Service.AdminSkills!.Select(s => s.Name).ToArray());
                Assert.True(File.Exists(rig.FileOf("nha-pho")));
                Assert.False(Directory.Exists(Path.Combine(rig.AdminDir, "mai-ton")));
            }
        }

        // ---------- Danh sách và nội dung lệch nhau ----------

        [Fact]
        public async Task ByteCountOrHash_NotMatchingTheContent_WritesNothing()
        {
            using (var rig = new AdminSkillRig())
            {
                rig.Server.SkillTexts["nha-pho"] = Nha;
                string sha = AdminSkillTestKit.Sha(Nha);
                int bytes = AdminSkillTestKit.Bytes(Nha);

                // Số byte lệch (SHA-256 đúng): không ghi.
                rig.Server.Machine = FakeDeviceServer.Active(skill: "[{\"ten\":\"nha-pho\",\"sha256\":\"" + sha + "\",\"byte\":" + (bytes + 1) + ",\"an\":false}]");
                await rig.Rig.CheckAsync();
                Assert.False(File.Exists(rig.FileOf("nha-pho")));
                Assert.Contains("goiSkill sha256", rig.Rig.Service.LastProblem);

                // SHA-256 trong danh sách là của nội dung khác, máy chủ gửi kèm đúng mã đó: không ghi.
                rig.Server.Machine = FakeDeviceServer.Active(skill: "[{\"ten\":\"nha-pho\",\"sha256\":\"" + AdminSkillTestKit.Sha(Mai) + "\",\"byte\":" + bytes + ",\"an\":false}]");
                rig.Server.Tamper = c => c["loai"].AsString == "goiSkill" ? JsonParser.Parse(c.ToJson().Replace(sha, AdminSkillTestKit.Sha(Mai))) : c;
                await rig.Rig.CheckAsync();
                Assert.False(File.Exists(rig.FileOf("nha-pho")));
                Assert.DoesNotContain(rig.Library.Skills, s => s.Label == SkillLabel.Admin);
            }
        }

        [Fact]
        public async Task PackageItems_WithBadNames_AreIgnored_AndNothingLeavesSkillsAdmin()
        {
            using (var rig = new AdminSkillRig())
            {
                rig.Assign(("nha-pho", Nha, false));
                string evil = AdminSkillTestKit.Md("thoat", "Thoát ra ngoài.");
                rig.Server.Tamper = c =>
                {
                    if (c["loai"].AsString != "goiSkill")
                    {
                        return c;
                    }

                    string item = "{\"ten\":\"../thoat\",\"sha256\":\"" + AdminSkillTestKit.Sha(evil) + "\",\"noiDung\":" + JsonWriter.Quote(evil) + "},"
                        + "{\"ten\":\"..\",\"sha256\":\"" + AdminSkillTestKit.Sha(evil) + "\",\"noiDung\":" + JsonWriter.Quote(evil) + "},";
                    return JsonParser.Parse(c.ToJson().Replace("\"goiSkill\":[", "\"goiSkill\":[" + item).Replace("\"conLai\":[]", "\"conLai\":[\"../x\",\"..\\\\y\"]"));
                };
                await rig.Rig.CheckAsync();
                Assert.True(File.Exists(rig.FileOf("nha-pho")));
                Assert.Single(rig.GoiSkillBodies); // conLai sai tên bị bỏ: không xin tiếp
                Assert.DoesNotContain(Directory.GetFiles(rig.Box.Root, "*", SearchOption.AllDirectories),
                    f => File.ReadAllText(f).Contains("Thoát ra ngoài."));
            }
        }

        // ---------- Số lượt goiSkill ----------

        [Fact]
        public async Task TwentySkills_OneByOne_AreAllFetched_AndAServerThatKeepsPromisingStopsAtOnce()
        {
            using (var rig = new AdminSkillRig())
            {
                var skills = Enumerable.Range(0, DeviceLimits.MaxAdminSkills)
                    .Select(i => ("s" + i, AdminSkillTestKit.Md("s" + i, "Skill số " + i + "."), false)).ToArray();
                rig.Assign(skills);
                rig.Server.SkillsPerAnswer = 1;
                await rig.Rig.CheckAsync();
                Assert.Equal(DeviceLimits.MaxAdminSkills, rig.GoiSkillBodies.Count);
                Assert.All(skills, s => Assert.True(File.Exists(rig.FileOf(s.Item1)), s.Item1));
            }

            using (var rig = new AdminSkillRig())
            {
                rig.Assign(("nha-pho", Nha, false), ("mai-ton", Mai, false));
                // Máy chủ chỉ hứa "còn lại", không gửi gì: dừng ngay, không lặp.
                rig.Server.Tamper = c => c["loai"].AsString == "goiSkill"
                    ? JsonParser.Parse(c.ToJson().Replace("\"goiSkill\":[", "\"goiSkill\":[],\"bo\":[").Replace("\"conLai\":[]", "\"conLai\":[\"nha-pho\",\"mai-ton\"]"))
                    : c;
                await rig.Rig.CheckAsync();
                Assert.Single(rig.GoiSkillBodies);

                // Máy chủ gửi một skill rồi hứa mãi skill không bao giờ gửi: lượt nào không có skill mới thì dừng.
                rig.Server.Tamper = c => c["loai"].AsString == "goiSkill"
                    ? JsonParser.Parse(c.ToJson().Replace("\"conLai\":[]", "\"conLai\":[\"mai-ton\"]"))
                    : c;
                rig.Server.SkillTexts.Remove("mai-ton");
                int before = rig.GoiSkillBodies.Count;
                await rig.Rig.CheckAsync();
                Assert.Equal(2, rig.GoiSkillBodies.Count - before);
                Assert.True(File.Exists(rig.FileOf("nha-pho")));
            }
        }

        // ---------- Hỏi nền và nút Kiểm tra lại cùng lúc ----------

        [Fact]
        public async Task WhileSkillsDownload_AnotherCheck_IsBusy_AndEachSkillIsWrittenOnce()
        {
            using (var rig = new AdminSkillRig())
            {
                rig.Assign(("nha-pho", Nha, false));
                var transport = new GatedTransport(rig.Server);
                var options = new DeviceServiceOptions(rig.Rig.Key.Config(), new MemoryDeviceStateStore(), transport, DeviceTestKit.Machine())
                {
                    ClockUtc = () => rig.Rig.Clock.Now,
                    AdminSkillStore = rig.Bridge,
                };
                using (var service = new DeviceService(options))
                {
                    Task<DeviceActionResult> first = service.CheckNowAsync();
                    await Until(() => transport.Waiting);
                    Assert.True(service.IsBusy);

                    rig.Rig.Clock.Advance(DeviceLimits.ManualCheckMinInterval + TimeSpan.FromSeconds(1));
                    Assert.Equal(DeviceActionOutcome.Busy, (await service.CheckNowAsync()).Outcome);
                    Assert.Equal(DeviceActionOutcome.Busy, (await service.EnterKeyAsync("4LHR-7LTW-TLT5-SXQQ")).Outcome);
                    Assert.False(File.Exists(rig.FileOf("nha-pho")));

                    transport.Open();
                    Assert.Equal(DeviceActionOutcome.Done, (await first).Outcome);
                    Assert.False(service.IsBusy);
                    Assert.Equal(1, transport.SkillCalls);
                    Assert.Equal(new UTF8Encoding(false).GetBytes(Nha), File.ReadAllBytes(rig.FileOf("nha-pho")));
                    Assert.Equal(new[] { SkillLocations.SkillFileName }, Directory.GetFiles(Path.Combine(rig.AdminDir, "nha-pho")).Select(Path.GetFileName).ToArray());
                }
            }
        }

        // ---------- Mã ngoại tuyến ----------

        [Fact]
        public async Task OfflineCode_ListingANewSkill_DownloadsNothing_AndLoadsNothingNew()
        {
            using (var rig = new AdminSkillRig())
            {
                rig.Assign(("nha-pho", Nha, false));
                await rig.Rig.CheckAsync();
                int calls = rig.Server.Calls;

                rig.Rig.Clock.Advance(TimeSpan.FromHours(1));
                string may = FakeDeviceServer.Active(skill: AdminSkillTestKit.List(AdminSkillTestKit.Entry("nha-pho", Nha), AdminSkillTestKit.Entry("mai-ton", Mai)));
                string content = "{\"v\":1,\"loai\":\"ngoaiTuyen\",\"ketQua\":\"ok\",\"maLoi\":null,\"maMay\":\"" + DeviceTestKit.MachineCodeOfGuid
                    + "\",\"nonce\":null,\"lucMayChu\":\"" + DeviceTestKit.Utc(rig.Rig.Clock.Now) + "\",\"may\":" + may
                    + ",\"hieuLucDen\":\"" + DeviceTestKit.Utc(rig.Rig.Clock.Now.AddDays(30)) + "\"}";
                Assert.Equal(DeviceActionOutcome.Done, rig.Rig.Service.ApplyOfflineCode(rig.Rig.Key.OfflineCode(content)).Outcome);
                Assert.Equal(calls, rig.Server.Calls);
                Assert.False(Directory.Exists(Path.Combine(rig.AdminDir, "mai-ton")));
                Assert.Equal(new[] { "nha-pho" }, rig.Library.Skills.Where(s => s.Label == SkillLabel.Admin).Select(s => s.Name).ToArray());

                // Có mạng lại: lần hỏi kế tiếp mới tải.
                rig.Assign(("nha-pho", Nha, false), ("mai-ton", Mai, false));
                await rig.Rig.CheckAsync();
                Assert.True(File.Exists(rig.FileOf("mai-ton")));
            }
        }

        // ---------- Bản add-in chưa nối máy chủ ----------

        [Fact]
        public void NotConnected_LoadsNoAdminSkill_EvenWithValidFilesOnDisk_AndForgetsNothing()
        {
            using (var box = new SkillSandbox())
            using (var key = new TestKey())
            {
                SkillSandbox.WriteSkill(box.Locations.AdminDirectory, "nha-pho", Nha);
                var options = new DeviceServiceOptions(new DeviceServerConfig(null, null, null), new MemoryDeviceStateStore(),
                    new FakeDeviceServer(key, new FakeClock(new DateTime(2026, 12, 9, 3, 0, 0, DateTimeKind.Utc))), DeviceTestKit.Machine());
                using (var service = new DeviceService(options))
                {
                    Assert.False(service.IsActive);
                    Assert.Null(service.AdminSkills);
                    var bridge = new AdminSkillBridge(new AdminSkillFolder(box.Locations.AdminDirectory), () => service.AdminSkills);
                    Assert.Empty(bridge.VerifiedSkills());
                    Assert.Null(bridge.AssignedNames());
                    var library = new SkillLibrary(box.Store, new VerifiedAdminSkillFolder(box.Locations.AdminDirectory, bridge));
                    bridge.Attach(library);
                    Assert.DoesNotContain(library.Skills, s => s.Label == SkillLabel.Admin);
                    Assert.True(File.Exists(Path.Combine(box.Locations.AdminDirectory, "nha-pho", SkillLocations.SkillFileName)), "không xoá gì");
                }
            }
        }

        [Fact]
        public async Task SavedList_EditedOnDisk_OrReadByAnUnconnectedBuild_LoadsNoAdminSkill_AndForgetsNothing()
        {
            using (var rig = new AdminSkillRig())
            {
                rig.Assign(("nha-pho", Nha, false));
                await rig.Rig.CheckAsync();
                rig.Library.MarkReviewed(NhaId);
                rig.Library.SetEnabled(NhaId, true);
                Assert.Contains("admin/nha-pho", rig.ClaudeSees());

                // Bản add-in khác (chưa nối máy chủ) đọc cùng file trạng thái: không có danh sách, không nạp skill Admin.
                var unconnected = new DeviceServiceOptions(new DeviceServerConfig(null, null, null), rig.Rig.Store, rig.Server, DeviceTestKit.Machine());
                using (var other = new DeviceService(unconnected))
                {
                    Assert.Null(other.AdminSkills);
                }

                // Ai đó sửa danh sách trong file trạng thái (thêm skill, giữ chữ ký cũ): chữ ký sai → không nạp skill Admin nào.
                string forged = rig.Rig.Key.Content(Content(DeviceRequest.Status, "n1",
                    FakeDeviceServer.Active(skill: AdminSkillTestKit.List(AdminSkillTestKit.Entry("nha-pho", Nha), AdminSkillTestKit.Entry("mai-ton", Mai)))));
                rig.Rig.Store.Update(s => s.EnvelopeContent = forged);
                Assert.Null(rig.Rig.Service.AdminSkills);
                Assert.Null(rig.Bridge.AssignedNames());
                rig.Library.Reload();
                Assert.DoesNotContain(rig.Library.Skills, s => s.Label == SkillLabel.Admin);
                Assert.DoesNotContain("admin/nha-pho", rig.ClaudeSees());

                // Lần hỏi sau có phong bì đúng: skill trở lại, vẫn "đã xem, đang bật" (không có thông tin thì không quên gì).
                // (Danh sách đúng không đổi so với lần nạp trước nên cầu nối không báo; kho nạp lại khi mở mục Skill vẽ.)
                await rig.Rig.CheckAsync();
                Assert.True(File.Exists(rig.FileOf("nha-pho")));
                rig.Library.Reload();
                Assert.Contains("admin/nha-pho", rig.ClaudeSees());
            }
        }

        // ---------- Xem rồi mới bật: skill xoá lúc kho chưa mở ----------

        [Fact]
        public async Task SkillRemovedWhileTheLibraryIsClosed_MustBeReviewedAgain_WhenAssignedAgain()
        {
            using (var rig = new AdminSkillRig())
            {
                rig.Assign(("nha-pho", Nha, false));
                await rig.Rig.CheckAsync();
                rig.Library.MarkReviewed(NhaId);
                rig.Library.SetEnabled(NhaId, true);
                Assert.Contains("admin/nha-pho", rig.ClaudeSees());

                // Lần mở Revit sau: quản lý thiết bị hỏi máy chủ lúc khởi động, khi khung chat (kho Skill vẽ) chưa mở. Chủ dự án đã
                // Xóa skill: thư mục bị xoá, không ai nghe tin "đã xoá".
                DeviceService? later = null;
                var bridge = new AdminSkillBridge(rig.Folder, () => later?.AdminSkills);
                var options = new DeviceServiceOptions(rig.Rig.Key.Config(), rig.Rig.Store, rig.Server, DeviceTestKit.Machine())
                {
                    ClockUtc = () => rig.Rig.Clock.Now,
                    AdminSkillStore = bridge,
                };
                using (later = new DeviceService(options))
                {
                    rig.Server.Machine = FakeDeviceServer.Active(skill: "[]");
                    rig.Rig.Clock.Advance(TimeSpan.FromHours(1));
                    Assert.Equal(DeviceActionOutcome.Done, (await later.CheckNowAsync()).Outcome);
                    Assert.False(Directory.Exists(Path.Combine(rig.AdminDir, "nha-pho")));

                    // Khung chat mở: kho nối vào bridge. Rồi chủ dự án gán lại đúng nội dung cũ.
                    var library = new SkillLibrary(rig.Box.Store, new VerifiedAdminSkillFolder(rig.AdminDir, bridge));
                    bridge.Attach(library);
                    rig.Assign(("nha-pho", Nha, false));
                    rig.Rig.Clock.Advance(TimeSpan.FromHours(1));
                    Assert.Equal(DeviceActionOutcome.Done, (await later.CheckNowAsync()).Outcome);

                    SkillEntry again = library.Find(NhaId)!;
                    Assert.True(again.NeedsReview, "gán lại sau khi Xóa thì khách phải xem lại (Đ9)");
                    Assert.False(again.Enabled);
                    Assert.DoesNotContain("admin/nha-pho", ClaudeSees(library));
                }
            }
        }

        [Fact]
        public async Task HiddenThenShownAgain_KeepsTheReview_AndIsNotDownloadedAgain()
        {
            using (var rig = new AdminSkillRig())
            {
                rig.Assign(("nha-pho", Nha, false));
                await rig.Rig.CheckAsync();
                rig.Library.MarkReviewed(NhaId);
                rig.Library.SetEnabled(NhaId, true);

                rig.Assign(("nha-pho", Nha, true));
                await rig.Rig.CheckAsync();
                Assert.DoesNotContain("admin/nha-pho", rig.ClaudeSees());

                rig.Assign(("nha-pho", Nha, false));
                await rig.Rig.CheckAsync();
                Assert.Single(rig.GoiSkillBodies);
                SkillEntry entry = rig.Library.Find(NhaId)!;
                Assert.False(entry.NeedsReview); // Ẩn rồi Thêm lại: hiện lại ngay (Quyết định tự chọn 4 của phần D)
                Assert.True(entry.Enabled);
                Assert.Contains("admin/nha-pho", rig.ClaudeSees());
            }
        }

        // ---------- Sửa skill Admin rồi lưu ----------

        [Fact]
        public async Task EditingAnAdminSkill_CreatesAYouSkill_AndNeverTouchesTheAdminFile()
        {
            using (var rig = new AdminSkillRig())
            {
                rig.Assign(("nha-pho", Nha, false));
                await rig.Rig.CheckAsync();
                byte[] before = File.ReadAllBytes(rig.FileOf("nha-pho"));
                rig.Library.MarkReviewed(NhaId);

                SkillEntry original = rig.Library.Find(NhaId)!;
                SkillEntry saved = rig.Library.Save(NhaId, new SkillDocument("nha-pho", original.Description, "Tường ngoài 250."));
                Assert.Equal(SkillLabel.You, saved.Label);
                Assert.Equal(before, File.ReadAllBytes(rig.FileOf("nha-pho")));
                Assert.Equal(new[] { SkillLocations.SkillFileName }, Directory.GetFiles(Path.Combine(rig.AdminDir, "nha-pho")).Select(Path.GetFileName).ToArray());
                Assert.False(rig.Library.Find(NhaId)!.Enabled);

                // Lần hỏi sau: file Admin vẫn đúng danh sách, không tải lại, skill You còn nguyên.
                await rig.Rig.CheckAsync();
                Assert.Single(rig.GoiSkillBodies);
                Assert.NotNull(rig.Library.Find(saved.Id));
            }
        }

        // ---------- Thư mục skills-admin ----------

        [Fact]
        public void SkillsAdminFolderItself_AsALink_IsNeitherWrittenReadNorEmptied()
        {
            using (var box = new SkillSandbox())
            {
                string outside = Path.Combine(box.Root, "ngoai");
                SkillSandbox.WriteSkill(outside, "nha-pho", Nha);
                string before = SkillSandbox.Snapshot(outside);
                Directory.CreateDirectory(Path.GetDirectoryName(box.Locations.AdminDirectory)!);
                AdminSkillLinks.MakeDirectoryLink(box.Locations.AdminDirectory, outside);

                var folder = new AdminSkillFolder(box.Locations.AdminDirectory);
                byte[] mai = new UTF8Encoding(false).GetBytes(Mai);
                Assert.False(folder.Write("mai-ton", AdminSkillTestKit.Sha(mai), mai));
                Assert.False(folder.IsCurrent("nha-pho", AdminSkillTestKit.Sha(Nha)));
                Assert.Empty(folder.RemoveExcept(Array.Empty<string>()));
                var manifest = new FixedManifest(new Dictionary<string, string> { ["nha-pho"] = AdminSkillTestKit.Sha(Nha) });
                Assert.Empty(new VerifiedAdminSkillFolder(box.Locations.AdminDirectory, manifest).Load());
                Assert.Equal(before, SkillSandbox.Snapshot(outside));
            }
        }

        [Fact]
        public void DanglingLink_WithASkillName_IsNotFollowed_WhenWriting()
        {
            using (var box = new SkillSandbox())
            {
                string gone = Path.Combine(box.Root, "da-xoa");
                Directory.CreateDirectory(gone);
                Directory.CreateDirectory(box.Locations.AdminDirectory);
                string link = Path.Combine(box.Locations.AdminDirectory, "nha-pho");
                AdminSkillLinks.MakeDirectoryLink(link, gone);
                Directory.Delete(gone);

                var folder = new AdminSkillFolder(box.Locations.AdminDirectory);
                byte[] good = new UTF8Encoding(false).GetBytes(Nha);
                Assert.False(folder.Write("nha-pho", AdminSkillTestKit.Sha(good), good));
                Assert.False(Directory.Exists(gone), "không tạo thư mục ở đích của lối tắt");
                Assert.Empty(folder.RemoveExcept(Array.Empty<string>()));
            }
        }

        [Fact]
        public void FileHeldOpen_DoesNotThrow_AndIsCleanedUpOnTheNextRun()
        {
            using (var box = new SkillSandbox())
            {
                var folder = new AdminSkillFolder(box.Locations.AdminDirectory);
                byte[] nha = new UTF8Encoding(false).GetBytes(Nha);
                Assert.True(folder.Write("nha-pho", AdminSkillTestKit.Sha(nha), nha));
                string file = Path.Combine(box.Locations.AdminDirectory, "nha-pho", SkillLocations.SkillFileName);
                byte[] changed = new UTF8Encoding(false).GetBytes(AdminSkillTestKit.Md("nha-pho", "Bản mới."));

                // Có chương trình khác đang mở file, không cho ghi / xoá (Windows khoá file; Linux thì không).
                using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    folder.Write("nha-pho", AdminSkillTestKit.Sha(changed), changed);
                    IReadOnlyList<string> removed = folder.RemoveExcept(Array.Empty<string>());
                    if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                    {
                        Assert.Empty(removed);
                        byte[] now = File.ReadAllBytes(file);
                        Assert.True(now.SequenceEqual(nha) || now.SequenceEqual(changed), "file không bị ghi dở");
                    }
                }

                // Lần đồng bộ sau (file đã đóng): xoá được, không còn file tạm.
                folder.RemoveExcept(Array.Empty<string>());
                Assert.False(Directory.Exists(Path.Combine(box.Locations.AdminDirectory, "nha-pho")));
                Assert.Empty(Directory.GetFiles(box.Locations.AdminDirectory, "*", SearchOption.AllDirectories));
            }
        }

        // ---------- hỗ trợ ----------

        private static IReadOnlyList<string> ClaudeSees(SkillLibrary library)
        {
            McpToolResult result = new SkillToolProvider(library).CallToolAsync("list_skills", JsonParser.Parse("{}"), CancellationToken.None).GetAwaiter().GetResult();
            return JsonParser.Parse(result.Text)["skills"].Items.Select(i => i["id"].AsString!).ToList();
        }

        private static async Task Until(Func<bool> condition)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(10);
            while (!condition())
            {
                Assert.True(DateTime.UtcNow < end, "quá 10 giây chờ");
                await Task.Delay(10).ConfigureAwait(false);
            }
        }

        private sealed class FixedManifest : IAdminSkillManifest
        {
            private readonly IReadOnlyDictionary<string, string> _items;

            public FixedManifest(IReadOnlyDictionary<string, string> items)
            {
                _items = items;
            }

            public IReadOnlyDictionary<string, string> VerifiedSkills() => _items;
        }

        /// <summary>Trả lời trạng thái ngay; giữ lời gọi goiSkill tới khi <see cref="Open"/>.</summary>
        private sealed class GatedTransport : IDeviceTransport
        {
            private readonly FakeDeviceServer _server;
            private readonly TaskCompletionSource<bool> _gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            private int _skillCalls;
            private volatile bool _waiting;

            public GatedTransport(FakeDeviceServer server)
            {
                _server = server;
            }

            public bool Waiting => _waiting;

            public int SkillCalls => Volatile.Read(ref _skillCalls);

            public void Open() => _gate.TrySetResult(true);

            public async Task<TransportResult> PostAsync(Uri webApp, string jsonBody, TimeSpan timeout, CancellationToken cancellationToken)
            {
                if (jsonBody.Contains("\"goiSkill\""))
                {
                    Interlocked.Increment(ref _skillCalls);
                    _waiting = true;
                    await _gate.Task.ConfigureAwait(false);
                }

                return await _server.PostAsync(webApp, jsonBody, timeout, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
