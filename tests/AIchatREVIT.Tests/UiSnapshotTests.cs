using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// Bước "ảnh giao diện" (09/12/2026): chương trình tests/AIchatREVIT.UiSnapshot vẽ khung chat ra PNG trên CI Windows. Kiểm nó
    /// nằm ngoài solution và bộ cài, không chạy tiến trình nào (không gọi Claude Code), và bước CI của nó không chặn CI.
    /// Ảnh thật chỉ vẽ được trên Windows (bước CI riêng).
    /// </summary>
    public sealed class UiSnapshotTests
    {
        private const string StepName = "- name: Chụp ảnh giao diện khung chat";

        [Fact]
        public void CiWorkflow_SnapshotsUi_WithoutBlockingCi_AndKeepsImagesAsArtifact()
        {
            string workflow = File.ReadAllText(RepoLayout.PathOf(".github", "workflows", "ci.yml"));
            int start = workflow.IndexOf(StepName, StringComparison.Ordinal);
            Assert.True(start > 0, "ci.yml thiếu bước chụp ảnh giao diện");
            int next = workflow.IndexOf("- name:", start + StepName.Length, StringComparison.Ordinal);
            string step = next > 0 ? workflow.Substring(start, next - start) : workflow.Substring(start);

            Assert.Contains("continue-on-error: true", step);
            Assert.Contains("if: ${{ !cancelled() && steps.scope.outputs.ui == 'true' }}", step); // ảnh chỉ cần build được, không chờ test xanh; chạy khi mức kiểm bật (CiScopeTests)
            Assert.Contains("tests/AIchatREVIT.UiSnapshot/AIchatREVIT.UiSnapshot.csproj", step);
            Assert.Contains("--out $outDir", step);
            Assert.Contains("exit=$code images=$count", step);

            // Ảnh 100% và index.html còn được in ra log dạng base64 (phiên cloud không tới được máy lưu artifact), có giới hạn cỡ.
            Assert.Contains("'*-100.png'", step);
            Assert.Contains("=====UIFILE $($file.Name) $($bytes.Length) $sha=====", step);
            Assert.Contains("=====UIEND $($file.Name)=====", step);
            Assert.Contains("-gt 6MB", step);

            // Ảnh lưu ở artifact riêng, sau bước lưu bản build (out/), để không lẫn vào bản add-in.
            Assert.Contains("name: AIchatREVIT-ui-${{ github.sha }}", workflow);
            Assert.Contains("path: out/_kiem-tra/ui/", workflow);
            int addinArtifact = workflow.IndexOf("name: AIchatREVIT-addin-", StringComparison.Ordinal);
            Assert.True(addinArtifact > 0 && addinArtifact < start, "bước chụp ảnh phải nằm sau bước lưu bản build");
        }

        [Fact]
        public void UiSnapshot_StaysOutOfSolutionInstallerAndBuildScript()
        {
            string project = RepoLayout.PathOf("tests", "AIchatREVIT.UiSnapshot", "AIchatREVIT.UiSnapshot.csproj");
            Assert.True(File.Exists(project));
            XDocument csproj = XDocument.Load(project);
            Assert.Contains(csproj.Descendants("ProjectReference"), e => ((string?)e.Attribute("Include") ?? string.Empty).Replace('\\', '/').EndsWith("src/AIchatREVIT.Chat/AIchatREVIT.Chat.csproj", StringComparison.Ordinal));

            Assert.DoesNotContain("UiSnapshot", File.ReadAllText(RepoLayout.PathOf("AIchatREVIT.sln")));
            Assert.DoesNotContain("UiSnapshot", File.ReadAllText(RepoLayout.PathOf("build.ps1")));
            foreach (string file in Directory.GetFiles(RepoLayout.PathOf("installer"), "*.*", SearchOption.AllDirectories))
            {
                Assert.DoesNotContain("UiSnapshot", File.ReadAllText(file));
            }
        }

        [Fact]
        public void UiSnapshot_StartsNoProcess()
        {
            string[] sources = Directory.GetFiles(RepoLayout.PathOf("tests", "AIchatREVIT.UiSnapshot"), "*.cs", SearchOption.TopDirectoryOnly);
            Assert.NotEmpty(sources);
            foreach (string file in sources)
            {
                string text = File.ReadAllText(file);
                foreach (string banned in new[] { "Process.Start", "ProcessStartInfo", "DllImport", "LibraryImport" })
                {
                    Assert.False(text.Contains(banned), Path.GetFileName(file) + " dùng " + banned);
                }
            }
        }
    }
}
