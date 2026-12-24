using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Xunit;

namespace AIchatREVIT.Tests.Projects
{
    /// <summary>TM2: bộ cài mang chương trình đọc PDF đúng một chỗ, kèm giấy phép; check-package.ps1 chỉ nhận đúng file đó.</summary>
    public sealed class ProjectPackageTests
    {
        [Fact]
        public void CheckPackage_AllowsOnlyTheHelperAtItsPlace()
        {
            string script = File.ReadAllText(RepoLayout.PathOf("installer", "check-package.ps1"));
            Assert.Contains("$allowedExecutables = @('AIchatREVIT/pdf/AIchatREVIT.PdfReader.exe', 'AIchatREVIT/cad/AIchatREVIT.CadReader.exe')", script);
        }

        [Fact]
        public void Addin_CopiesTheNet48Helper_AndTheLicences_IntoItsOwnFolder()
        {
            string csproj = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "AIchatREVIT.Addin.csproj"));
            Assert.Contains("SetTargetFramework=\"TargetFramework=net48\"", csproj);
            Assert.Contains("ReferenceOutputAssembly=\"false\"", csproj);
            Assert.Contains(@"$(_AddinPackageDir)AIchatREVIT\pdf\", csproj);
            Assert.Contains(@"installer\giay-phep\*.txt", csproj);
        }

        [Fact]
        public void Addin_CopiesTheNet48CadReader_AndItsLicences_IntoItsOwnFolder()
        {
            string csproj = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Addin", "AIchatREVIT.Addin.csproj"));
            Assert.Contains(@"..\AIchatREVIT.CadReader\AIchatREVIT.CadReader.csproj", csproj);
            Assert.Contains(@"$(_AddinPackageDir)AIchatREVIT\cad\", csproj);
            Assert.Contains(@"installer\giay-phep-cad\*.txt", csproj);
            string helper = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.CadReader", "AIchatREVIT.CadReader.csproj"));
            Assert.Contains("<PackageReference Include=\"ACadSharp\" Version=\"[3.8.67]\" />", helper);
        }

        [Theory]
        [InlineData("ACadSharp-3.8.67-LICENSE.txt", "MIT License")]
        [InlineData("CSUtilities-LICENSE.txt", "MIT License")]
        [InlineData("dotnet-maintenance-packages-LICENSE.txt", "The MIT License (MIT)")]
        [InlineData("DANH-SACH.txt", "ACadSharp 3.8.67")]
        public void CadLicenceFiles_ArePresent(string file, string expected) =>
            Assert.Contains(expected, File.ReadAllText(RepoLayout.PathOf("installer", "giay-phep-cad", file)));

        [Fact]
        public void Installer_CompressesTheFourCopiesTogether()
        {
            string iss = File.ReadAllText(RepoLayout.PathOf("installer", "AIchatREVIT.iss")).Replace("\r\n", "\n");
            Assert.Contains("\nSolidCompression=yes\n", iss);
            Assert.Contains("\nLZMADictionarySize=65536\n", iss);
            Assert.DoesNotContain("solidbreak", iss);
        }

        [Fact]
        public void HelperLimits_MatchTheAddin()
        {
            // Chương trình phụ không tham chiếu mã add-in nên chép hai con số: phải bằng nhau.
            string program = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.PdfReader", "Program.cs"));
            Assert.Equal(20L * 1024 * 1024, AIchatREVIT.Chat.Projects.ProjectLimits.MaxPdfBytes);
            Assert.Contains("MaxInputBytes = 20 * 1024 * 1024;", program);
            Assert.Equal(20 * 1024 * 1024, AIchatREVIT.Chat.Projects.ProjectLimits.MaxExtractedChars);
            Assert.Contains("MaxChars = 20 * 1024 * 1024;", program);
        }

        [Theory]
        [InlineData("PdfPig-0.1.16-LICENSE.txt", "Apache License")]
        [InlineData("PdfPig-0.1.16-NOTICES.txt", "Adobe Glyph List")]
        [InlineData("dotnet-maintenance-packages-LICENSE.txt", "The MIT License (MIT)")]
        [InlineData("DANH-SACH.txt", "PdfPig 0.1.16")]
        public void LicenceFiles_ArePresent(string file, string expected) =>
            Assert.Contains(expected, File.ReadAllText(RepoLayout.PathOf("installer", "giay-phep", file)));
    }
}
