using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Bước test N10: cách add-in nối chế độ "Xem trước" (chỉ kiểm được bằng đọc mã, vì add-in cần Revit). Bộ ráp của test
    /// (<c>NghiemThuRig</c>) tự ráp chuỗi riêng, nên các test đường thật không bắt được lỗi nối ở add-in, ví dụ quên báo cổng khi lượt
    /// bắt đầu (nút "Xem trước" vẫn hiện, khách tưởng đang xem trước mà lệnh ghi chạy thật).
    /// </summary>
    public sealed class PreviewWiringTests
    {
        [Fact]
        public void Addin_ReportsEveryTurnToTheSameGate_InsideTheFirstRunGuard()
        {
            List<(string Rel, string Code)> src = StaticSources.Of(StaticSources.AllProjects).ToList();

            // Một chỗ dựng lớp báo lượt và phía khung chat của cổng: SafetyServices.
            Assert.Equal(new[] { "src/AIchatREVIT.Addin/SafetyServices.cs" }, src.Where(s => s.Code.Contains("new PreviewChatBackend(")).Select(s => s.Rel).ToArray());
            Assert.Equal(new[] { "src/AIchatREVIT.Addin/SafetyServices.cs" }, src.Where(s => s.Code.Contains("new DelegateChatPreviewSession(")).Select(s => s.Rel).ToArray());
            string services = src.Single(s => s.Rel == "src/AIchatREVIT.Addin/SafetyServices.cs").Code;

            // Phía khung chat gọi đúng hai hàm của cổng McpHost truyền cho ToolService (ToolGate), không phải cổng khác.
            Assert.Contains("PreviewGate toolGate = ToolGate;", services);
            Assert.Contains("new DelegateChatPreviewSession(toolGate.StartChatTurn, toolGate.TakePlanLines)", services);
            Assert.Single(Regex.Matches(services, @"new DelegateChatPreviewSession\(").Cast<Match>());

            // Guard: cổng thiết bị trong cùng, rồi lớp báo cổng xem trước, rồi lớp chặn lần chạy đầu / BeginTurn (chưa đồng ý thì
            // cổng không được báo gì), bộ đếm ảnh ngoài cùng.
            int guard = services.IndexOf("public static IChatBackend Guard(IChatBackend backend)", StringComparison.Ordinal);
            Assert.True(guard > 0);
            string body = services.Substring(guard, services.IndexOf("\n        }", guard, StringComparison.Ordinal) - guard);
            int device = body.IndexOf("backend = DeviceHost.Guard(backend);", StringComparison.Ordinal);
            int preview = body.IndexOf("backend = new PreviewChatBackend(backend, Preview);", StringComparison.Ordinal);
            // Sau bước gộp đợt 2 (MG): cùng một hàm báo lượt mới gọi gate.BeginTurn() rồi FamilyLibrarySession.Shared.NewChatMessage()
            // (M5: số lần nạp family đếm theo lượt chat); hai lời gọi nằm trong cùng lớp chặn lần chạy đầu.
            int firstRun = body.IndexOf("new GuardedChatBackend(backend, () => firstRun.IsComplete, Notices, () =>", StringComparison.Ordinal);
            Assert.True(device > 0 && preview > device && firstRun > preview, "Thứ tự trong SafetyServices.Guard: thiết bị → báo cổng xem trước → lần chạy đầu.");
            int beginTurn = body.IndexOf("gate.BeginTurn();", firstRun, StringComparison.Ordinal);
            int newMessage = body.IndexOf("FamilyLibrarySession.Shared.NewChatMessage();", firstRun, StringComparison.Ordinal);
            Assert.True(beginTurn > firstRun && newMessage > beginTurn, "Lượt mới: gate.BeginTurn() rồi FamilyLibrarySession.Shared.NewChatMessage(), cùng trong lớp chặn lần chạy đầu.");
            Assert.Single(Regex.Matches(body, @"gate\.BeginTurn\(").Cast<Match>());
            Assert.Single(Regex.Matches(body, @"PreviewChatBackend\(").Cast<Match>());

            // Khung chat gắn đúng phía khung chat đó (một lần, chỉ ở ChatPaneHost), và gửi cờ của lượt cho bên trả lời.
            Assert.Equal(new[] { "src/AIchatREVIT.Addin/ChatPaneHost.cs" }, src.Where(s => s.Code.Contains(".AttachPreview(")).Select(s => s.Rel).ToArray());
            string pane = src.Single(s => s.Rel == "src/AIchatREVIT.Addin/ChatPaneHost.cs").Code;
            Assert.Contains("viewModel.AttachPreview(SafetyServices.Preview);", pane);
            Assert.Single(Regex.Matches(pane, @"\.AttachPreview\(").Cast<Match>());
            Assert.Contains("SafetyServices.Guard(claude.Backend)", pane);
            string vm = src.Single(s => s.Rel == "src/AIchatREVIT.Chat.Core/ViewModels/ChatViewModel.cs").Code;
            Assert.Contains("new ChatTurnRequest(text, turn.Preview)", vm);
            Assert.Equal(new[] { "src/AIchatREVIT.Chat.Core/ViewModels/ChatViewModel.cs" }, src.Where(s => Regex.IsMatch(s.Code, @"new ChatTurnRequest\([^)]*,")).Select(s => s.Rel).ToArray());
        }

        [Fact]
        public void ChatPane_PreviewToggle_BoundToTheViewModel_LockedDuringATurn()
        {
            string xaml = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Chat", "Views", "ChatPane.xaml"));
            int start = xaml.IndexOf("<ToggleButton x:Name=\"PreviewToggle\"", StringComparison.Ordinal);
            Assert.True(start > 0);
            string toggle = xaml.Substring(start, xaml.IndexOf("/>", start, StringComparison.Ordinal) - start);
            Assert.Contains("IsChecked=\"{Binding IsPreviewMode, Mode=TwoWay}\"", toggle);
            Assert.Contains("IsEnabled=\"{Binding CanTogglePreview}\"", toggle);
            Assert.Contains("Visibility=\"{Binding HasPreview, Converter={StaticResource BoolToVisibility}}\"", toggle);
            Assert.DoesNotContain("Command=", toggle); // lệnh + IsChecked hai chiều sẽ đổi trạng thái hai lần mỗi lần bấm
            Assert.Contains("<views:PreviewCard", xaml);
        }
    }
}
