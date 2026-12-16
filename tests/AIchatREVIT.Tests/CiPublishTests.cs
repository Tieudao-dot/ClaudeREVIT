using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// Canh ci.yml và build/ci-scope.ps1 cho việc "tự đăng bản dùng thử" (chủ dự án chốt 16/12/2026, docs/ban-giao/dang-ban-thu.md):
    /// job đăng là chỗ DUY NHẤT có quyền ghi, chỉ chạy ở nhánh ban-thu sau job build xanh và đủ bước, chỉ dùng gh và token của lần chạy,
    /// đăng nháp rồi mới công bố, chỉ đăng đúng AIchatREVIT-Setup-&lt;số&gt;-thu.exe. Test đọc chữ của file workflow; không chạy được GitHub,
    /// nên "bước đăng chạy thật" vẫn chỉ thử được trên repo build.
    /// </summary>
    public sealed class CiPublishTests
    {
        private const string PublishJobKey = "\n  dang-ban-thu:";

        private static string RawWorkflow() => File.ReadAllText(RepoLayout.PathOf(".github", "workflows", "ci.yml")).Replace("\r\n", "\n");

        /// <summary>Workflow bỏ các dòng chú thích (dòng bắt đầu bằng #), để chữ trong chú thích không làm test sai.</summary>
        private static string Workflow() => string.Join("\n", RawWorkflow().Split('\n').Where(l => !l.TrimStart().StartsWith("#", StringComparison.Ordinal)));

        private static string PublishJob()
        {
            string workflow = Workflow();
            int start = workflow.IndexOf(PublishJobKey, StringComparison.Ordinal);
            Assert.True(start > 0, "ci.yml thiếu job dang-ban-thu");
            Assert.Equal(workflow.LastIndexOf(PublishJobKey, StringComparison.Ordinal), start);
            return workflow.Substring(start);
        }

        private static string BuildJob()
        {
            string workflow = Workflow();
            int start = workflow.IndexOf("\n  build:", StringComparison.Ordinal);
            int end = workflow.IndexOf(PublishJobKey, StringComparison.Ordinal);
            Assert.True(start > 0 && end > start, "ci.yml: job build phải đứng trước job dang-ban-thu");
            return workflow.Substring(start, end - start);
        }

        private static string Step(string job, string name)
        {
            string marker = "- name: " + name + "\n";
            int start = job.IndexOf(marker, StringComparison.Ordinal);
            Assert.True(start >= 0, "thiếu bước " + name);
            int next = job.IndexOf("\n      - name:", start + marker.Length, StringComparison.Ordinal);
            return next > 0 ? job.Substring(start, next - start) : job.Substring(start);
        }

        // ---- 1. Chạy ở đâu, khi nào ----

        [Fact]
        public void PublishJob_RunsOnlyOnTheBanThuBranch_AfterAGreenBuildWithTheReadyFlag()
        {
            string job = PublishJob();
            Assert.Contains("\n    needs: build\n", job);
            string condition = Regex.Match(job, @"\n    if: (.*)\n").Groups[1].Value;
            Assert.Contains("github.ref == 'refs/heads/ban-thu'", condition);
            Assert.Contains("needs.build.result == 'success'", condition);
            Assert.Contains("needs.build.outputs.ready == 'true'", condition);
            Assert.Contains("github.repository == 'truongbk/AIchatREVIT-build'", condition);

            // Chỉ MỘT job có needs, và nó là job đăng; job build không phụ thuộc gì.
            Assert.Single(Regex.Matches(Workflow(), @"\n    needs:"));
            Assert.DoesNotContain("needs:", BuildJob());
            Assert.Contains("runs-on: ubuntu-latest", job);
            Assert.DoesNotContain("vars.CI_RUNNER", job);

            // Không kích bởi yêu cầu gộp, lần chạy khác hay tag: chỉ push các nhánh đã chốt và chạy tay.
            string workflow = Workflow();
            Assert.DoesNotContain("pull_request", workflow);
            Assert.DoesNotContain("workflow_run", workflow);
            Assert.DoesNotContain("tags:", workflow);
        }

        [Fact]
        public void PushTriggers_AddBanThu_WithoutWideningTheRvtPatterns()
        {
            string yml = RawWorkflow();
            Match m = Regex.Match(yml, @"push:\s*\n\s*branches:\s*\n((?:\s*(?:#[^\n]*|-\s*'[^']*')\s*\n)+)");
            Assert.True(m.Success);
            string[] patterns = Regex.Matches(m.Groups[1].Value, @"-\s*'([^']*)'").Cast<Match>().Select(x => x.Groups[1].Value).ToArray();
            Assert.Equal(new[] { "rvt/**-test", "rvt/lv1-gop*", "ban-thu" }, patterns);
        }

        // ---- 2. Quyền ----

        [Fact]
        public void OnlyThePublishJobCanWrite_EveryOtherJobAndTheWorkflowAreReadOnly()
        {
            string workflow = Workflow();
            string job = PublishJob();

            // Mọi chữ ": write" trong file (kể cả scope khác như id-token) nằm trong job đăng, và đúng một lần.
            Assert.Single(Regex.Matches(workflow, @":\s*write\b"));
            Assert.Single(Regex.Matches(job, @"\n      contents: write\n"));
            Assert.DoesNotContain("write-all", workflow);
            Assert.Single(Regex.Matches(workflow, @"contents: write"));

            // Quyền mặc định của cả file và quyền của job build là chỉ đọc, ghi rõ từng chỗ.
            Assert.Matches(new Regex(@"\npermissions:\n  contents: read\n"), workflow);
            string build = BuildJob();
            Assert.Matches(new Regex(@"\n    permissions:\n      contents: read\n"), build);
            Assert.DoesNotContain("write", Regex.Match(build, @"\n    permissions:\n(      .*\n)+").Value);
            Assert.Matches(new Regex(@"\n    permissions:\n      contents: write\n"), job);
        }

        [Fact]
        public void NoSecretBeyondTheSigningOnes_AndThePublishJobUsesOnlyTheRunsOwnToken()
        {
            string job = PublishJob();
            Assert.DoesNotContain("secrets.", job);
            Assert.Contains("GH_TOKEN: ${{ github.token }}", job);
            foreach (Match secret in Regex.Matches(Workflow(), @"secrets\.\w+"))
            {
                Assert.Contains(secret.Value, new[] { "secrets.AICHAT_SIGN_PFX_BASE64", "secrets.AICHAT_SIGN_PFX_PASSWORD" });
            }

            // Không token cá nhân, không dán token vào dòng lệnh hay URL.
            Assert.DoesNotContain("GH_PAT", job);
            Assert.DoesNotContain("x-access-token", job);
            Assert.DoesNotMatch(@"https://[^\s/]*:[^\s/]*@", job);
        }

        [Fact]
        public void PublishJob_UsesNoThirdPartyAction_OnlyGhFromTheMachine()
        {
            string job = PublishJob();
            string[] uses = Regex.Matches(job, @"\buses:\s*(\S+)").Cast<Match>().Select(x => x.Groups[1].Value).ToArray();
            Assert.Equal(new[] { "actions/checkout@v4", "actions/download-artifact@v4" }, uses);
            foreach (string forbidden in new[] { "softprops", "action-gh-release", "create-release", "ncipollo", "marvinpinto", "peaceiris" })
            {
                Assert.DoesNotContain(forbidden, job, StringComparison.OrdinalIgnoreCase);
            }

            // Đăng bằng gh có sẵn: tạo, đính, sửa, xoá nháp; không dùng API thô để ghi.
            Assert.Contains("gh release create", job);
            Assert.DoesNotContain("curl -X", job);
            Assert.DoesNotContain("gh api", job);
        }

        // ---- 3. Cờ "đủ bước" ----

        [Fact]
        public void BuildJob_ProvesEveryMandatoryStepRanAndPassed_AndThePublishJobChecksTheFlag()
        {
            string build = BuildJob();
            Assert.Contains("ready: ${{ steps.ready.outputs.ready }}", build);
            string ready = Step(build, "Chốt - đủ bước để đăng bản thử?");
            Assert.Contains("id: ready", ready);
            Assert.Contains("if: ${{ always() && github.ref == 'refs/heads/ban-thu' }}", ready);
            Assert.DoesNotContain("continue-on-error", ready);

            // Cả bốn vùng của mức kiểm phải bật, và mỗi bước bắt buộc phải có kết quả (outcome) 'success'.
            foreach (string area in new[] { "dotnet", "installer", "ui", "pdf" })
            {
                Assert.Contains("steps.scope.outputs." + area, ready);
            }

            foreach (string id in new[] { "scope", "node-server", "node-build", "build", "install-full", "install-trial", "signtest", "upload-thu", "loopback", "pdf", "ui" })
            {
                Assert.Contains("steps." + id + ".outcome", ready);
                Assert.Contains("id: " + id + "\n", build);
            }

            Assert.Contains("-ne 'success'", ready);
            Assert.Contains("BỊ BỎ QUA", ready);
            Assert.Contains("CI_ALLOW_INSTALL_TESTS", ready);
            Assert.Contains("GITHUB_STEP_SUMMARY", ready);
            Assert.Contains("ready=$($ready.ToString().ToLowerInvariant())", ready);

            // Cờ mặc định rỗng (không đủ): job đăng yêu cầu đúng 'true', rồi kiểm lại lần nữa ở bước đầu.
            string job = PublishJob();
            Assert.Contains("BUILD_READY: ${{ needs.build.outputs.ready }}", job);
            Assert.Contains("if [ \"$BUILD_READY\" != \"true\" ]; then", Step(job, "Kiểm cờ đủ bước của job build"));
        }

        [Fact]
        public void EveryStepThatTheReadyFlagReadsIsStillThere_AndNoneIsDisabledForBanThu()
        {
            string build = BuildJob();
            string[] gated =
            {
                "Thử cài, cài đè, gỡ, cài lại bộ cài (kể cả bằng tài khoản thường)",
                "Thử cài bản cài thử (không quản lý thiết bị)",
            };
            foreach (string name in gated)
            {
                string step = Step(build, name);
                Assert.Contains("steps.scope.outputs.installer == 'true'", step);
                Assert.DoesNotContain("ban-thu", step); // không có đường riêng nào cho ban-thu bỏ qua bước
            }

            // Node: test của script đăng bản thử chạy mọi lần, kể cả khi chỉ sửa tài liệu hay máy chủ.
            string node = Step(build, "Test script đăng bản thử (Node)");
            Assert.Contains("run: node --test \"build/test/*.test.js\"", node);
            Assert.DoesNotContain("if:", node);
            Assert.DoesNotContain("continue-on-error", node);
            Assert.DoesNotContain("if:", Step(build, "Test máy chủ quản lý thiết bị (Apps Script, Node)"));
        }

        // ---- 4. Nháp trước, công bố sau ----

        [Fact]
        public void PublishJob_CreatesADraft_AttachesTheFile_ChecksIt_ThenPublishes_AndCleansUpOnFailure()
        {
            string job = PublishJob();
            int plan = job.IndexOf("- name: Kiểm file và lập kế hoạch đăng", StringComparison.Ordinal);
            int draft = job.IndexOf("gh release create", StringComparison.Ordinal);
            int upload = job.IndexOf("gh release upload", StringComparison.Ordinal);
            int check = job.IndexOf("- name: Kiểm tên và dung lượng file trên bản nháp", StringComparison.Ordinal);
            int publish = job.IndexOf("gh release edit", StringComparison.Ordinal);
            int cleanup = job.IndexOf("- name: Dọn bản nháp hỏng nếu đăng lỗi giữa chừng", StringComparison.Ordinal);
            Assert.True(plan > 0 && plan < draft && draft < upload && upload < check && check < publish && publish < cleanup,
                "thứ tự phải là: kế hoạch → tạo nháp → đính file → kiểm → công bố → dọn khi lỗi");

            Assert.Contains("--draft --prerelease", job);
            Assert.Contains("--target \"$GITHUB_SHA\"", job); // thẻ trỏ đúng commit đã build và kiểm
            Assert.Contains("--draft=false --prerelease --latest=false", job); // công bố nhưng giữ Pre-release
            Assert.Single(Regex.Matches(job, @"gh release create"));
            Assert.Single(Regex.Matches(job, @"gh release edit"));
            Assert.DoesNotContain("--clobber", job); // không bao giờ ghi đè file đã đăng
            Assert.DoesNotContain("gh release create \"$TAG\" \"", job); // không đính file lúc tạo: đính ở bước riêng rồi kiểm

            string verify = Step(job, "Kiểm tên và dung lượng file trên bản nháp");
            foreach (string expected in new[] { ".assets | length", "\"$count\" = \"1\"", "\"$name\" = \"$ASSET\"", "\"$size\" = \"$SIZE\"", "\"$state\" = \"uploaded\"" })
            {
                Assert.Contains(expected, verify);
            }

            string cleanupStep = job.Substring(cleanup);
            Assert.Contains("if: failure() && steps.draft.outcome == 'success'", cleanupStep);
            Assert.Contains("gh release delete \"$TAG\" --yes", cleanupStep);
            Assert.Contains("isDraft", cleanupStep); // chỉ xoá khi còn là bản nháp, không đụng bản đã công bố
            Assert.DoesNotContain("--cleanup-tag", job);
        }

        [Fact]
        public void PublishJob_AlreadyPublishedNumber_IsASkipWithAPromptWarning_NotAFailure_AndAnOldDraftIsRemovedFirst()
        {
            string job = PublishJob();
            string skip = Step(job, "Số này đã đăng, không đăng lại");
            Assert.Contains("if: steps.plan.outputs.action == 'skip'", skip);
            Assert.Contains("::warning", skip);
            Assert.Contains("SỐ NÀY ĐÃ ĐĂNG, KHÔNG ĐĂNG LẠI", skip);
            Assert.DoesNotContain("exit 1", skip);

            string plan = Step(job, "Kiểm file và lập kế hoạch đăng");
            Assert.Contains("git ls-remote --tags origin", plan);
            Assert.Contains("gh release view", plan);
            Assert.Contains("--existing-file existing.txt", plan);
            Assert.Contains("release not found", plan); // lỗi lạ của gh thì dừng, không đoán là "chưa có"
            Assert.Contains("gh release delete \"$tag\" --yes", plan); // bản nháp sót từ lần đăng hỏng trước
            foreach (string step in new[] { "Tạo Release nháp (Pre-release)", "Đính file cài thử vào bản nháp", "Kiểm tên và dung lượng file trên bản nháp", "Công bố (bỏ nháp, giữ Pre-release)" })
            {
                Assert.Contains("if: steps.plan.outputs.action == 'publish'", Step(job, step));
            }
        }

        [Fact]
        public void PublishJob_HasItsOwnConcurrencyGroupThatNeverCancels_AndTheWorkflowDoesNotCancelBanThu()
        {
            string job = PublishJob();
            Assert.Matches(new Regex(@"\n    concurrency:\n      group: dang-ban-thu\n      cancel-in-progress: false\n"), job);
            Assert.Contains("cancel-in-progress: ${{ github.ref != 'refs/heads/ban-thu' }}", Workflow());
        }

        // ---- 5. Chỉ đăng đúng file -thu.exe ----

        [Fact]
        public void PublishesOnlyTheTrialInstaller_NeverTheFullInstallerOrOut()
        {
            string job = PublishJob();
            Assert.Contains("name: AIchatREVIT-SetupThu-${{ github.sha }}", job);
            Assert.DoesNotContain("AIchatREVIT-Setup-${{ github.sha }}", job);
            Assert.DoesNotContain("AIchatREVIT-addin-", job);
            Assert.DoesNotContain("out/", job);

            string plan = Step(job, "Kiểm file và lập kế hoạch đăng");
            Assert.Contains("\"${#files[@]}\" -ne 1", plan); // đúng một file
            Assert.Contains("AIchatREVIT-Setup-*-thu.exe)", plan);
            Assert.Contains("node build/dang-ban-thu.js --props Directory.Build.props --file \"$asset_path\"", plan);

            // Chỉ một lệnh đính file, và là file của kế hoạch (đã kiểm tên); không dùng ký tự đại diện.
            Assert.Single(Regex.Matches(job, @"gh release upload"));
            Assert.Contains("gh release upload \"$TAG\" \"$ASSET_PATH\"", job);
            Assert.DoesNotMatch(@"gh release upload[^\n]*\*", job);

            // Job build lưu đúng file đó thành artifact riêng.
            string artifact = Step(BuildJob(), "Lưu file cài thử để tải về");
            Assert.Contains("name: AIchatREVIT-SetupThu-${{ github.sha }}", artifact);
            Assert.Contains("path: out/installer-thu/*.exe", artifact);
        }

        [Fact]
        public void CheckoutKeepsDefaultsAndDownloadsTheArtifactOfThisRun()
        {
            string job = PublishJob();
            Assert.DoesNotContain("ref:", job); // mã của đúng commit đã build
            Assert.Contains("      - name: Tải file cài thử của lần build này\n        uses: actions/download-artifact@v4", job);
        }

        // ---- 6. build/ci-scope.ps1 ----

        [Fact]
        public void CiScope_TreatsBanThuAsAFinalRun()
        {
            string script = File.ReadAllText(RepoLayout.PathOf("build", "ci-scope.ps1"));
            Assert.Contains("($Branch -ceq 'ban-thu')", script);
            Assert.Contains("$isFinalBranch = (($Branch -like 'rvt/*-gop*') -or ($Branch -ceq 'ban-thu'))", script);
        }

        // ---- 7. Hướng dẫn và checklist ----

        [Fact]
        public void Guide_HasNoOpenDecisionMarkerExceptTheOneKnownOpenPoint_AndWarnsAboutTheUnsignedInstaller()
        {
            string guide = File.ReadAllText(RepoLayout.PathOf("docs", "huong-dan-dang-ban-thu.md"));
            Assert.Contains("nhà phát hành không xác định", guide);
            Assert.Contains("CI_ALLOW_INSTALL_TESTS", guide);
            Assert.Contains("Workflow permissions", guide);
            Assert.Contains("Read repository contents", guide);
            foreach (Match marker in Regex.Matches(guide, @"\[chờ chốt[^\]]*\]"))
            {
                Assert.Contains("điểm (b)", marker.Value); // chỉ còn dấu ở cách đưa commit mới vào ban-thu (chờ chủ dự án chọn)
            }

            string checklist = File.ReadAllText(RepoLayout.PathOf("docs", "checklist-dang-ban-thu.md"));
            Assert.Contains("chưa chạy thật", checklist);
            Assert.Contains("docs/checklist-dang-ban-thu.md", File.ReadAllText(RepoLayout.PathOf("build.ps1")));
        }
    }
}
