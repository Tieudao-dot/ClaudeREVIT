using System;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.M0
{
    /// <summary>
    /// Đợt nâng cấp 2 (M0): hai loại mới <see cref="TypeKind.CurtainWall"/> (<c>kind=curtain_wall</c>) và
    /// <see cref="TypeKind.Mullion"/> (<c>kind=mullion</c>) cho M3 (vách kính). <c>kind=wall</c> giữ nguyên như trước.
    /// </summary>
    public sealed class M0TypeKindTests
    {
        [Theory]
        [InlineData("curtain_wall", "Curtain Wall: Storefront", "Walls")]
        [InlineData("mullion", "Rectangular Mullion: 50 x 150mm", "Curtain Wall Mullions")]
        public void ListTypes_ReadsTheCurtainWallKinds(string kind, string fullName, string category)
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(ToolNames.ListTypes, "{\"kind\":\"" + kind + "\"}");
                Assert.Equal(kind, result["kind"].AsString);
                JsonValue type = Assert.Single(result["types"].Items);
                Assert.Equal(fullName, type["name"].AsString);
                Assert.Equal(category, type["category"].AsString);
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void KindNames_AndErrorWords_ForTheNewKinds()
        {
            Assert.Equal(TypeKind.CurtainWall, ReadTools.ParseKind("curtain_wall"));
            Assert.Equal(TypeKind.Mullion, ReadTools.ParseKind("mullion"));
            Assert.Equal("curtain wall type", ToolContext.KindName(TypeKind.CurtainWall));
            Assert.Equal("mullion type", ToolContext.KindName(TypeKind.Mullion));

            // Thêm vào cuối enum: số của các loại cũ không đổi. Đợt LV1 (luồng L1) thêm Ceiling, Railing, Material ở cuối, sau hai loại này.
            Assert.Equal(new[] { TypeKind.CurtainWall, TypeKind.Mullion, TypeKind.Ceiling, TypeKind.Railing, TypeKind.Material },
                Enum.GetValues(typeof(TypeKind)).Cast<TypeKind>().Skip(Enum.GetValues(typeof(TypeKind)).Length - 5));

            var context = new ToolContext(new FakeRevit(), new ConfirmDestructiveGate(new FakeConfirmation()));
            Assert.Equal("Curtain Wall: Storefront", context.FindType(TypeKind.CurtainWall, "storefront", "curtain_wall_type", "").FullName);
            ToolException none = Assert.Throws<ToolException>(() => context.FindType(TypeKind.Mullion, null, "mullion_type", "Use list_types kind=mullion."));
            Assert.Contains("mullion type", none.Message);
        }

        [Fact]
        public void KindWall_IsUnchanged()
        {
            using (var h = new ToolHarness())
            {
                JsonValue walls = h.Ok(ToolNames.ListTypes, "{\"kind\":\"wall\"}");
                Assert.DoesNotContain(walls["types"].Items, t => t["name"].AsString == "Curtain Wall: Storefront");
                Assert.All(walls["types"].Items, t => Assert.True(t["id"].AsInt64 < 90000, t["name"].AsString));
            }
        }
    }
}
