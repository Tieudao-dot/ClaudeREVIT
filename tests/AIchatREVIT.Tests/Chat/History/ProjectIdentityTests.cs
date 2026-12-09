using AIchatREVIT.Chat.History;
using Xunit;

namespace AIchatREVIT.Tests.Chat.History
{
    /// <summary>Danh tính file dự án cho lịch sử trò chuyện (đợt N7, điểm Đ2): bốn kiểu file, tên file lịch sử không lộ tên dự án.</summary>
    public sealed class ProjectIdentityTests
    {
        private const string Creation = "6F1C2A3B-1111-4000-8000-00000000000A";

        [Fact]
        public void CloudModel_UsesModelGuid_EvenWhenWorkshared()
        {
            ProjectIdentity identity = ProjectIdentity.From(new DocumentFacts
            {
                RuntimeKey = "doc:1",
                IsCloud = true,
                CloudModelGuid = "{A1B2C3D4-0000-4000-8000-0000000000C1}",
                IsWorkshared = true,
                CentralPath = "Autodesk Docs://Du an/Nha A.rvt",
                PathName = @"C:\Users\an\AppData\Local\Autodesk\Revit\Cache\abc.rvt",
                CreationGuid = Creation,
                Title = "Nha A",
            });

            Assert.Equal(ProjectIdentityKind.Cloud, identity.Kind);
            Assert.Equal("a1b2c3d4-0000-4000-8000-0000000000c1", identity.Key);
            Assert.Equal("6f1c2a3b-1111-4000-8000-00000000000a", identity.CreationGuid);
            Assert.True(identity.IsSaved);
        }

        [Fact]
        public void Workshared_UsesCentralPath_SoEveryLocalCopySharesHistory()
        {
            ProjectIdentity local1 = ProjectIdentity.From(new DocumentFacts
            {
                RuntimeKey = "doc:1", IsWorkshared = true, CentralPath = @"\\may-chu\du-an\Nha B.rvt", PathName = @"C:\Users\an\Nha B_an.rvt",
            });
            ProjectIdentity local2 = ProjectIdentity.From(new DocumentFacts
            {
                RuntimeKey = "doc:2", IsWorkshared = true, CentralPath = @"//MAY-CHU/du-an/nha b.rvt", PathName = @"D:\khac\Nha B_binh.rvt",
            });

            Assert.Equal(ProjectIdentityKind.Central, local1.Kind);
            Assert.Equal(local1.HistoryCode, local2.HistoryCode);
            Assert.True(local1.SameHistoryAs(local2));
            Assert.Equal("Nha B_an.rvt", local1.DisplayName);
        }

        [Fact]
        public void Workshared_WithoutCentralPath_FallsBackToFilePath()
        {
            ProjectIdentity identity = ProjectIdentity.From(new DocumentFacts { RuntimeKey = "doc:1", IsWorkshared = true, PathName = @"C:\a\b.rvt" });
            Assert.Equal(ProjectIdentityKind.File, identity.Kind);
        }

        [Fact]
        public void PlainFile_UsesPath_CaseAndSlashInsensitive()
        {
            ProjectIdentity a = ProjectIdentity.From(new DocumentFacts { RuntimeKey = "doc:1", PathName = @"C:\Du an\Nha C.rvt" });
            ProjectIdentity b = ProjectIdentity.From(new DocumentFacts { RuntimeKey = "doc:2", PathName = "c:/du an/NHA C.RVT" });
            ProjectIdentity other = ProjectIdentity.From(new DocumentFacts { RuntimeKey = "doc:3", PathName = @"C:\Du an\Nha D.rvt" });

            Assert.Equal(ProjectIdentityKind.File, a.Kind);
            Assert.Equal(a.HistoryCode, b.HistoryCode);
            Assert.NotEqual(a.HistoryCode, other.HistoryCode);
            Assert.Equal("Nha C.rvt", a.DisplayName);
        }

        [Fact]
        public void Unsaved_HasNoHistoryFile_AndOnlyMatchesItself()
        {
            ProjectIdentity a = ProjectIdentity.From(new DocumentFacts { RuntimeKey = "doc:1", PathName = "  ", Title = "Project1" });
            ProjectIdentity b = ProjectIdentity.From(new DocumentFacts { RuntimeKey = "doc:2", Title = "Project1" });

            Assert.Equal(ProjectIdentityKind.Unsaved, a.Kind);
            Assert.False(a.IsSaved);
            Assert.Null(a.HistoryCode);
            Assert.False(a.SameHistoryAs(b));
            Assert.True(a.SameHistoryAs(ProjectIdentity.From(new DocumentFacts { RuntimeKey = "doc:1" })));
            Assert.Equal("Project1", a.DisplayName);
        }

        [Fact]
        public void CloudFlagWithoutGuid_FallsBack()
        {
            ProjectIdentity identity = ProjectIdentity.From(new DocumentFacts { RuntimeKey = "doc:1", IsCloud = true, CloudModelGuid = "00000000-0000-0000-0000-000000000000", PathName = @"C:\x.rvt" });
            Assert.Equal(ProjectIdentityKind.File, identity.Kind);
        }

        [Fact]
        public void HistoryCode_IsHex_AndDoesNotRevealTheProjectName()
        {
            ProjectIdentity identity = ProjectIdentity.From(new DocumentFacts { RuntimeKey = "doc:1", PathName = @"C:\Bi mat\Benh vien Bach Mai.rvt" });
            Assert.Matches("^[0-9a-f]{32}$", identity.HistoryCode);
            Assert.DoesNotContain("bach", identity.HistoryCode!.ToLowerInvariant());

            // Cùng khoá nhưng khác loại (đường dẫn file / file trung tâm) là hai lịch sử khác nhau.
            ProjectIdentity central = ProjectIdentity.From(new DocumentFacts { RuntimeKey = "doc:2", IsWorkshared = true, CentralPath = @"C:\Bi mat\Benh vien Bach Mai.rvt" });
            Assert.NotEqual(identity.HistoryCode, central.HistoryCode);
        }

        [Fact]
        public void None_IsTheNoDocumentState()
        {
            Assert.True(ProjectIdentity.None.IsNone);
            Assert.False(ProjectIdentity.None.IsSaved);
            Assert.False(ProjectIdentity.From(new DocumentFacts { RuntimeKey = "doc:9" }).IsNone);
        }
    }
}
