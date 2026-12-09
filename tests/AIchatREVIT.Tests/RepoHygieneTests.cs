using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace AIchatREVIT.Tests
{
    /// <summary>
    /// Kiểm cấu trúc repo theo CLAUDE.md: đủ các project, không có file của Autodesk, chứng thư, khoá hay
    /// file mô hình Revit; file .addin khớp lớp điểm vào.
    /// </summary>
    public sealed class RepoHygieneTests
    {
        private static readonly string[] SkippedDirectories = { ".git", "bin", "obj", "out", ".vs", ".idea", "TestResults", "node_modules", ".nuget" };

        private static readonly Regex ForbiddenFile = new Regex(
            @"^(RevitAPI.*\.dll|RevitAPIUI.*\.dll|AdWindows\.dll|UIFramework.*\.dll|.*\.(pfx|p12|pem|snk|key|rvt|rfa|rte|rft))$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        [Theory]
        [InlineData("src", "AIchatREVIT.Addin", "AIchatREVIT.Addin.csproj")]
        [InlineData("src", "AIchatREVIT.Chat", "AIchatREVIT.Chat.csproj")]
        [InlineData("src", "AIchatREVIT.Chat.Core", "AIchatREVIT.Chat.Core.csproj")]
        [InlineData("src", "AIchatREVIT.Agent", "AIchatREVIT.Agent.csproj")]
        [InlineData("src", "AIchatREVIT.Mcp", "AIchatREVIT.Mcp.csproj")]
        [InlineData("src", "AIchatREVIT.Tools", "AIchatREVIT.Tools.csproj")]
        [InlineData("src", "AIchatREVIT.Json", "AIchatREVIT.Json.csproj")]
        [InlineData("tests", "AIchatREVIT.Tests", "AIchatREVIT.Tests.csproj")]
        [InlineData("tests", "AIchatREVIT.FakeClaude", "AIchatREVIT.FakeClaude.csproj")]
        public void Project_Exists(string folder, string project, string file)
        {
            Assert.True(File.Exists(RepoLayout.PathOf(folder, project, file)), folder + "/" + project + "/" + file);
        }

        [Fact]
        public void Repo_HasNoForbiddenFiles()
        {
            var found = new List<string>();
            Walk(new DirectoryInfo(RepoLayout.Root), found);
            Assert.True(found.Count == 0, "File không được có trong repo: " + string.Join(", ", found));
        }

        [Fact]
        public void AddinManifest_MatchesEntryPoint()
        {
            XDocument manifest = XDocument.Load(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "AIchatREVIT.addin"));
            XElement addIn = Assert.Single(manifest.Root!.Elements("AddIn"));

            Assert.Equal("Application", (string?)addIn.Attribute("Type"));
            Assert.Equal(@"AIchatREVIT\AIchatREVIT.Addin.dll", (string?)addIn.Element("Assembly"));
            Assert.Equal("AIchatREVIT.Addin.App", (string?)addIn.Element("FullClassName"));
            Assert.True(Guid.TryParse((string?)addIn.Element("AddInId"), out _), "AddInId phải là GUID");
            Assert.False(string.IsNullOrWhiteSpace((string?)addIn.Element("VendorId")));

            string appSource = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "App.cs"));
            Assert.Contains("namespace AIchatREVIT.Addin", appSource);
            Assert.Contains("public sealed class App : IExternalApplication", appSource);
        }

        [Fact]
        public void RevitApiPackages_AreReferenceOnly()
        {
            string targets = File.ReadAllText(RepoLayout.PathOf("build", "Revit.targets"));
            foreach (string package in new[] { "Nice3point.Revit.Api.RevitAPI\"", "Nice3point.Revit.Api.RevitAPIUI\"" })
            {
                string line = targets.Split('\n').Single(l => l.Contains("Include=\"" + package));
                Assert.Contains("ExcludeAssets=\"runtime\"", line);
                Assert.Contains("PrivateAssets=\"all\"", line);
            }
        }

        [Fact]
        public void RevitProps_CoversSupportedRevitVersions()
        {
            string props = File.ReadAllText(RepoLayout.PathOf("build", "Revit.props"));
            var expected = new Dictionary<string, string>
            {
                ["2024"] = "net48",
                ["2025"] = "net8.0-windows",
                ["2026"] = "net8.0-windows",
                ["2027"] = "net10.0-windows",
            };

            foreach (KeyValuePair<string, string> pair in expected)
            {
                var pattern = new Regex(
                    @"'\$\(RevitVersion\)' == '" + pair.Key + @"'"">\s*<TargetFramework>" + Regex.Escape(pair.Value) + @"</TargetFramework>\s*<RevitApiPackageVersion>" + pair.Key + @"\.",
                    RegexOptions.CultureInvariant);
                Assert.True(pattern.IsMatch(props), "Revit " + pair.Key + " phải build trên " + pair.Value + " với gói " + pair.Key + ".x");
            }
        }

        private static void Walk(DirectoryInfo directory, List<string> found)
        {
            foreach (FileInfo file in directory.GetFiles())
            {
                if (ForbiddenFile.IsMatch(file.Name))
                {
                    found.Add(file.FullName.Substring(RepoLayout.Root.Length));
                }
            }

            foreach (DirectoryInfo child in directory.GetDirectories())
            {
                if (!SkippedDirectories.Contains(child.Name, StringComparer.OrdinalIgnoreCase))
                {
                    Walk(child, found);
                }
            }
        }
    }
}
