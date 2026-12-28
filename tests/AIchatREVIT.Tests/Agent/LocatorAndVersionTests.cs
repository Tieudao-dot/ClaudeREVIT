using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Agent;
using Xunit;

namespace AIchatREVIT.Tests.Agent
{
    /// <summary>Máy Windows giả: biến môi trường theo phạm vi và vài file.</summary>
    internal sealed class FakeEnvironment : ISystemEnvironment
    {
        private readonly Dictionary<string, byte[]> _files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<(EnvironmentScope, string), string> _variables = new Dictionary<(EnvironmentScope, string), string>();

        public bool IsWindows { get; set; } = true;

        public List<string> ProbedFiles { get; } = new List<string>();

        public FakeEnvironment Var(string name, string value, EnvironmentScope scope = EnvironmentScope.Process)
        {
            _variables[(scope, name.ToUpperInvariant())] = value;
            return this;
        }

        public FakeEnvironment Exe(string path) => File(path, new byte[] { (byte)'M', (byte)'Z', 0x90, 0 });

        public FakeEnvironment File(string path, byte[] content)
        {
            _files[path] = content;
            return this;
        }

        public string? GetVariable(string name, EnvironmentScope scope) =>
            _variables.TryGetValue((scope, name.ToUpperInvariant()), out string? value) ? value : null;

        public bool FileExists(string path)
        {
            ProbedFiles.Add(path);
            return _files.ContainsKey(path);
        }

        public byte[] ReadFirstBytes(string path, int count) =>
            _files.TryGetValue(path, out byte[]? bytes) ? bytes.Take(count).ToArray() : new byte[0];
    }

    public sealed class ClaudeLocatorTests
    {
        private static FakeEnvironment BaseMachine() => new FakeEnvironment()
            .Var("USERPROFILE", @"C:\Users\An")
            .Var("APPDATA", @"C:\Users\An\AppData\Roaming")
            .Var("LOCALAPPDATA", @"C:\Users\An\AppData\Local");

        [Fact]
        public void NativeInstall_IsFoundFirst()
        {
            FakeEnvironment env = BaseMachine()
                .Exe(@"C:\Users\An\.local\bin\claude.exe")
                .Exe(@"C:\Tools\claude.exe")
                .Var("PATH", @"C:\Tools");

            ClaudeLocation? found = new ClaudeLocator(env).Locate();

            Assert.NotNull(found);
            Assert.Equal(@"C:\Users\An\.local\bin\claude.exe", found!.Path);
            Assert.Equal("native", found.Source);
        }

        [Fact]
        public void OverrideVariable_WinsOverEverything()
        {
            FakeEnvironment env = BaseMachine()
                .Exe(@"C:\Users\An\.local\bin\claude.exe")
                .Exe(@"D:\Portable\claude.exe")
                .Var(ClaudeLocator.OverrideVariable, "\"D:\\Portable\\claude.exe\"");

            Assert.Equal(@"D:\Portable\claude.exe", new ClaudeLocator(env).Locate()!.Path);
        }

        [Fact]
        public void UserPathSavedInRegistry_IsSearched_WhenRevitStartedBeforeInstall()
        {
            FakeEnvironment env = BaseMachine()
                .Var("PATH", @"C:\Windows\system32")
                .Var("PATH", @"%USERPROFILE%\bin;C:\Other", EnvironmentScope.User)
                .Exe(@"C:\Users\An\bin\claude.exe");

            Assert.Equal(@"C:\Users\An\bin\claude.exe", new ClaudeLocator(env).Locate()!.Path);
        }

        [Fact]
        public void WindowsApps_IsSkipped_ClaudeDesktopIsNotClaudeCode()
        {
            FakeEnvironment env = BaseMachine()
                .Var("PATH", @"C:\Users\An\AppData\Local\Microsoft\WindowsApps;C:\Tools")
                .Exe(@"C:\Users\An\AppData\Local\Microsoft\WindowsApps\claude.exe")
                .Exe(@"C:\Tools\claude.exe");

            var locator = new ClaudeLocator(env);
            Assert.DoesNotContain(locator.PathDirectories(), d => d.EndsWith("WindowsApps", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(@"C:\Tools\claude.exe", locator.Locate()!.Path);
        }

        [Fact]
        public void NpmShim_LeadsToNativeBinary_AndPlaceholderIsRejected()
        {
            const string npmDir = @"C:\Users\An\AppData\Roaming\npm";
            const string binary = npmDir + @"\node_modules\@anthropic-ai\claude-code\bin\claude.exe";
            FakeEnvironment env = BaseMachine()
                .Var("PATH", npmDir)
                .File(npmDir + @"\claude.cmd", new byte[] { (byte)'@' })
                .File(binary, new byte[] { (byte)'#', (byte)'!' });

            // Bản npm cài lỗi để lại file giữ chỗ (không phải file chạy được): không nhận.
            Assert.Null(new ClaudeLocator(env).Locate());

            env.Exe(binary);
            ClaudeLocation? found = new ClaudeLocator(env).Locate();
            Assert.Equal(binary, found!.Path);
            Assert.Equal("PATH (npm)", found.Source);
        }

        [Fact]
        public void WinGetLink_IsLastResort()
        {
            FakeEnvironment env = BaseMachine().Exe(@"C:\Users\An\AppData\Local\Microsoft\WinGet\Links\claude.exe");
            Assert.Equal("WinGet", new ClaudeLocator(env).Locate()!.Source);
        }

        [Fact]
        public void NothingInstalled_ReturnsNull_AndPathIsDeduplicated()
        {
            FakeEnvironment env = BaseMachine()
                .Var("PATH", @"C:\A;C:\A\;;""C:\B""")
                .Var("PATH", @"c:\a;C:\C", EnvironmentScope.Machine);

            var locator = new ClaudeLocator(env);
            Assert.Null(locator.Locate());
            Assert.Equal(new[] { @"C:\A", @"C:\B", @"C:\C" }, locator.PathDirectories());
        }

        [Fact]
        public void NonWindows_UsesPlainName_AndColonSeparator()
        {
            FakeEnvironment env = new FakeEnvironment { IsWindows = false }
                .Var("HOME", "/home/an")
                .Var("PATH", "/usr/bin:/opt/claude")
                .File("/opt/claude/claude", new byte[] { 1 });

            Assert.Equal("/opt/claude/claude", new ClaudeLocator(env).Locate()!.Path);
        }
    }

    public sealed class ClaudeVersionTests
    {
        [Theory]
        [InlineData("2.1.340 (Claude Code)", 2, 1, 340)]
        [InlineData("2.1.340 (Claude Code)\n", 2, 1, 340)]
        [InlineData("\uFEFF 3.0.1 (Claude Code)\r\nmore", 3, 0, 1)]
        [InlineData("2.2.0-beta.1 (Claude Code)", 2, 2, 0)]
        public void Parse_AcceptsClaudeCodeOutput(string output, int major, int minor, int patch)
        {
            Assert.True(ClaudeVersion.TryParseVersionOutput(output, out ClaudeVersion version));
            Assert.Equal(new ClaudeVersion(major, minor, patch), version);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Claude 0.10.1")]
        [InlineData("2.1.340")]
        [InlineData("v2.1.340 (Claude Code)")]
        [InlineData("error: unknown option '--version'")]
        [InlineData("some text\n2.1.340 (Claude Code)")]
        public void Parse_RejectsOtherPrograms(string? output)
        {
            Assert.False(ClaudeVersion.TryParseVersionOutput(output, out _));
        }

        [Fact]
        public void Compare_IsNumeric_NotTextual()
        {
            Assert.True(new ClaudeVersion(2, 1, 340) > new ClaudeVersion(2, 1, 99));
            Assert.True(new ClaudeVersion(2, 10, 0) > new ClaudeVersion(2, 9, 999));
            Assert.True(new ClaudeVersion(3, 0, 0) > new ClaudeVersion(2, 99, 99));
            Assert.Equal("2.1.340", new ClaudeVersion(2, 1, 340).ToString());
        }

        [Theory]
        [InlineData(2, 1, 247, ClaudeVersionCheck.TooOld)]
        [InlineData(2, 1, 248, ClaudeVersionCheck.Verified)]
        [InlineData(2, 1, 340, ClaudeVersionCheck.Verified)]
        [InlineData(2, 1, 999, ClaudeVersionCheck.Verified)]
        [InlineData(2, 2, 0, ClaudeVersionCheck.NewerThanVerified)]
        [InlineData(3, 0, 0, ClaudeVersionCheck.NewerThanVerified)]
        [InlineData(1, 9, 0, ClaudeVersionCheck.TooOld)]
        public void Policy_UsesMinimumAndVerifiedVersions(int major, int minor, int patch, ClaudeVersionCheck expected)
        {
            Assert.Equal(expected, ClaudeVersionPolicy.Check(new ClaudeVersion(major, minor, patch), ClaudeCodeLimits.MinimumVersion, ClaudeCodeLimits.VerifiedVersion));
        }

        [Fact]
        public void Policy_OlderMinorButSupported()
        {
            Assert.Equal(
                ClaudeVersionCheck.OlderButSupported,
                ClaudeVersionPolicy.Check(new ClaudeVersion(2, 0, 5), new ClaudeVersion(2, 0, 0), new ClaudeVersion(2, 1, 340)));
        }
    }
}
