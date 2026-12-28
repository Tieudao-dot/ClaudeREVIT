using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;
using Xunit;

namespace AIchatREVIT.Tests.Tools.Nc0
{
    /// <summary>
    /// Đợt nâng cấp N0: các loại mới của <see cref="TypeKind"/> (dầm, mái, cầu thang, khung tên, loại khung nhìn, kiểu ghi kích
    /// thước, tag) đọc được qua <c>list_types</c> và <see cref="ToolContext.FindType"/>, để N2, N3, N4 chỉ việc dùng.
    /// </summary>
    public sealed class TypeKindTests
    {
        [Fact]
        public void EveryTypeKind_HasExactlyOneKindName_AndItsOwnWordInErrors()
        {
            List<TypeKind> all = Enum.GetValues(typeof(TypeKind)).Cast<TypeKind>().ToList();
            Assert.Equal(all.OrderBy(k => k), ReadTools.KindNames.Select(k => k.Value).OrderBy(k => k));
            Assert.Equal(ReadTools.KindNames.Count, ReadTools.KindNames.Select(k => k.Key).Distinct(StringComparer.Ordinal).Count());
            foreach (KeyValuePair<string, TypeKind> pair in ReadTools.KindNames)
            {
                Assert.Equal(pair.Value, ReadTools.ParseKind(pair.Key));
                Assert.Matches("^[a-z0-9_]+$", pair.Key);
            }

            Assert.Equal(all.Count, all.Select(ToolContext.KindName).Distinct(StringComparer.Ordinal).Count());
            Assert.Throws<ToolException>(() => ReadTools.ParseKind("not_a_kind")); // "ceiling" thành loại hợp lệ ở đợt LV1 (luồng L1)
        }

        [Theory]
        [InlineData("beam", "M_Concrete-Rectangular Beam: 300 x 600mm", "Structural Framing")]
        [InlineData("roof", "Basic Roof: Generic - 400mm", "Roofs")]
        [InlineData("stairs", "Assembled Stair: 190mm max riser 250mm going", "Stairs")]
        [InlineData("title_block", "A1 metric: A1", "Title Blocks")]
        [InlineData("floor_plan_view", "Floor Plan: Floor Plan", "Views")]
        [InlineData("section_view", "Section: Building Section", "Views")]
        [InlineData("view_3d", "3D View: 3D View", "Views")]
        [InlineData("dimension", "Linear Dimension Style: Diagonal - 3mm Arial", "Dimensions")]
        public void ListTypes_ReadsEachNewKind(string kind, string fullName, string category)
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(ToolNames.ListTypes, "{\"kind\":\"" + kind + "\"}");
                Assert.Equal(kind, result["kind"].AsString);
                JsonValue type = Assert.Single(result["types"].Items);
                Assert.Equal(fullName, type["name"].AsString);
                Assert.Equal(category, type["category"].AsString);
                Assert.Null(type["thickness_mm"].AsDouble);
                Assert.Null(type["placement"].AsString);
                Assert.Empty(h.Revit.Committed);
            }
        }

        [Fact]
        public void ListTypes_Tag_ListsTagTypesOfSeveralCategories_AndFiltersByName()
        {
            using (var h = new ToolHarness())
            {
                JsonValue result = h.Ok(ToolNames.ListTypes, "{\"kind\":\"tag\"}");
                Assert.Equal(3, result["total"].AsInt64);
                Assert.Equal(new[] { "Door Tags", "Room Tags", "Window Tags" }, result["types"].Items.Select(t => t["category"].AsString).OrderBy(c => c, StringComparer.Ordinal));
                JsonValue rooms = h.Ok(ToolNames.ListTypes, "{\"kind\":\"tag\",\"name_contains\":\"room\"}");
                Assert.Equal("M_Room Tag: Room Tag", Assert.Single(rooms["types"].Items)["name"].AsString);
            }
        }

        [Fact]
        public void OldKinds_DoNotSeeTheNewTypes()
        {
            using (var h = new ToolHarness())
            {
                foreach (string kind in new[] { "wall", "floor", "column", "door", "window", "family" })
                {
                    JsonValue result = h.Ok(ToolNames.ListTypes, "{\"kind\":\"" + kind + "\"}");
                    Assert.All(result["types"].Items, t => Assert.True(t["id"].AsInt64 < 90000, kind + ": " + t["name"].AsString));
                }
            }
        }

        [Fact]
        public void FindType_UsesTheProjectDefault_ForTheNewKindsThatHaveOne_AndNamesTheKindInErrors()
        {
            var revit = new FakeRevit();
            var context = new ToolContext(revit, new ConfirmDestructiveGate(new FakeConfirmation()));
            Assert.Equal("Basic Roof: Generic - 400mm", context.FindType(TypeKind.Roof, null, "roof_type", "Use list_types kind=roof.").FullName);
            Assert.Equal("Assembled Stair: 190mm max riser 250mm going", context.FindType(TypeKind.Stairs, null, "stairs_type", "").FullName);
            Assert.Equal("Floor Plan: Floor Plan", context.FindType(TypeKind.FloorPlanView, null, "view_type", "").FullName);
            Assert.Equal("Linear Dimension Style: Diagonal - 3mm Arial", context.FindType(TypeKind.Dimension, null, "dimension_type", "").FullName);
            Assert.Equal("A1 metric: A1", context.FindType(TypeKind.TitleBlock, "a1", "title_block", "").FullName);

            ToolException noDefault = Assert.Throws<ToolException>(() => context.FindType(TypeKind.Beam, null, "beam_type", ""));
            Assert.Contains("no beam type was given", noDefault.Message);
            Assert.Contains("M_Concrete-Rectangular Beam: 300 x 600mm", noDefault.Message);

            ToolException notFound = Assert.Throws<ToolException>(() => context.FindType(TypeKind.Tag, "Wall Tag", "tag_type", "Use list_types kind=tag."));
            Assert.Contains("tag type", notFound.Message);
            Assert.Contains("Use list_types kind=tag.", notFound.Message);
        }

        [Fact]
        public void RealRevitBackend_ReadsEveryTypeKind()
        {
            // Lớp Revit thật không chạy được ngoài Revit: kiểm mã có nhánh đọc cho mọi loại (thiếu nhánh thì list_types của loại đó
            // rơi vào nhánh mặc định và trả danh sách sai).
            string backend = File.ReadAllText(RepoLayout.PathOf("src", "AIchatREVIT.Tools", "RevitBackend.cs"));
            int getTypes = backend.IndexOf("public IReadOnlyList<TypeInfo> GetTypes(TypeKind kind)", StringComparison.Ordinal);
            Assert.True(getTypes >= 0);
            string body = backend.Substring(getTypes, backend.IndexOf("public long? GetDefaultTypeId", getTypes, StringComparison.Ordinal) - getTypes);
            var familySymbolKinds = new[] { TypeKind.Column, TypeKind.Door, TypeKind.Window, TypeKind.Family };
            foreach (TypeKind kind in Enum.GetValues(typeof(TypeKind)))
            {
                if (familySymbolKinds.Contains(kind))
                {
                    // Bốn loại có từ giai đoạn 3 đi chung nhánh FamilySymbol, phân loại ở KindOf.
                    Assert.Contains("TypeKind." + kind, backend.Substring(backend.IndexOf("KindOf(FamilySymbol", StringComparison.Ordinal)));
                }
                else
                {
                    Assert.Matches(new Regex(@"case TypeKind\." + kind + @":"), body);
                }
            }
        }
    }
}
