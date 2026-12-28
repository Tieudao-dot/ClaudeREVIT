using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools.Nc0
{
    /// <summary>
    /// Đợt nâng cấp N0: NHÓM LỆNH THỬ, chỉ có trong test (không vào <c>src/</c>, không vào danh mục thật). Viết đúng theo
    /// <c>docs/nang-cap/cho-cam.md</c> để chứng minh "thêm file nhóm + một dòng đăng ký là đủ": lệnh hiện trong <c>tools/list</c>
    /// với tên tiếng Việt, mẫu ghi được <see cref="WriteToolSamples"/> gom, cổng an toàn và Transaction như mọi lệnh ghi.
    /// Khác lệnh thật ở hai chỗ (vì test không sửa được <c>src/</c>): số giới hạn nằm ở đây thay cho <c>ToolLimits.Nc&lt;N&gt;.cs</c>,
    /// và thao tác ghi giả khai ở <see cref="IDemoMarkerWriter"/> thay cho <c>IRevitWriter</c> trong <c>Backend.Nc&lt;N&gt;.cs</c>.
    /// </summary>
    internal static class DemoMarkerTools
    {
        public const string ListMarkers = "demo_list_markers";
        public const string PlaceMarkers = "demo_place_markers";
        public const string PlaceScopedMarker = "demo_place_scoped_marker";
        public const string Unsampled = "demo_unsampled_write";

        /// <summary>Số trong test (lệnh thật để ở <c>ToolLimits.Nc&lt;N&gt;.cs</c>).</summary>
        public const int MaxMarkers = 200;

        /// <summary>Nhóm thử chính: một lệnh đọc, một lệnh ghi.</summary>
        public static readonly IToolGroup Group = new ToolGroup(
            "nc0-demo",
            new ToolEntry(ListMarkers, "Xem điểm đánh dấu (thử)", CreateList),
            new ToolEntry(PlaceMarkers, "Đặt điểm đánh dấu (thử)", () => CreatePlace(PlaceMarkers, WriteScope.Normal)));

        /// <summary>Nhóm thử cách mở bước hoàn tác kiểu cầu thang (<see cref="WriteScope.StairsEdit"/>).</summary>
        public static readonly IToolGroup ScopeGroup = new ToolGroup(
            "nc0-demo-scope",
            new ToolEntry(PlaceScopedMarker, "Đặt điểm đánh dấu theo scope (thử)", () => CreatePlace(PlaceScopedMarker, WriteScope.StairsEdit)));

        /// <summary>Nhóm thử có lệnh ghi KHÔNG có mẫu: SafetyBypassTests phải đòi.</summary>
        public static readonly IToolGroup UnsampledGroup = new ToolGroup(
            "nc0-demo-unsampled",
            new ToolEntry(Unsampled, "Lệnh ghi thiếu mẫu (thử)", () => CreatePlace(Unsampled, WriteScope.Normal)));

        /// <summary>Tên mọi lệnh thử (để test "mẫu nào cũng thuộc một lệnh có thật hoặc lệnh thử").</summary>
        public static readonly string[] AllNames = { ListMarkers, PlaceMarkers, PlaceScopedMarker, Unsampled };

        /// <summary>Danh mục thật cộng các nhóm thử: đúng "một dòng đăng ký" (thêm nhóm vào cuối danh sách nhóm).</summary>
        public static IReadOnlyList<ToolSpec> CatalogWith(params IToolGroup[] extra) => ToolCatalog.Create(ToolGroups.All.Concat(extra));

        private static ToolSpec CreateList() => new ToolSpec(
            ListMarkers,
            "Test-only tool: list the demo markers in the model with id and position in mm. Read-only.",
            new ObjectSchema()
                .Optional("limit", new NumberSchema("Maximum number of markers to return.", 1, MaxMarkers, integer: true, defaultValue: MaxMarkers)),
            writes: false,
            destructive: false,
            prepare: args =>
            {
                int limit = Args.Int(args, "limit", MaxMarkers);
                return context =>
                {
                    List<ElementSummary> markers = ((IDemoMarkerReader)context.Backend).DemoMarkers().ToList();
                    JsonValue items = JsonValue.NewArray();
                    foreach (ElementSummary marker in markers.Take(limit))
                    {
                        items.Append(JsonValue.NewObject().Add("id", marker.Id).Add("position", Args.PointJson(context, marker.Point ?? default(XY))));
                    }

                    return JsonValue.NewObject().Add("total", markers.Count).Add("markers", items);
                };
            });

        private static ToolSpec CreatePlace(string name, WriteScope scope)
        {
            ObjectSchema point = new ObjectSchema()
                .Required("x_mm", new NumberSchema("X in mm.", -ToolLimits.MaxCoordinateMm, ToolLimits.MaxCoordinateMm))
                .Required("y_mm", new NumberSchema("Y in mm.", -ToolLimits.MaxCoordinateMm, ToolLimits.MaxCoordinateMm));
            ObjectSchema schema = new ObjectSchema()
                .Required("level", new StringSchema("Exact level name.", 1, ToolLimits.MaxNameLength))
                .Required("points", new ArraySchema("Marker positions in mm.", point, 1, MaxMarkers));
            return new ToolSpec(
                name,
                "Test-only tool: place demo markers at points (mm) on a level, all in one undo step. Returns the new ids.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    string levelName = Args.Str(args, "level")!;
                    List<XY> pointsMm = args["points"].Items.Select(Args.PointMm).ToList();
                    return context =>
                    {
                        LevelInfo level = context.FindLevel(levelName, "level");
                        List<XY> points = pointsMm.Select(p => new XY(context.Units.Mm(p.X), context.Units.Mm(p.Y))).ToList();
                        var intent = new WriteIntent(name, points.Count, false, "Đặt " + points.Count + " điểm đánh dấu (thử).", scope: scope);
                        WriteOutcome<IReadOnlyList<long>> outcome = context.Write(intent, writer => ((IDemoMarkerWriter)writer).PlaceDemoMarkers(level.Id, points));
                        return JsonValue.NewObject()
                            .Add("created", outcome.Value.Count)
                            .Add("ids", Args.Ids(outcome.Value))
                            .Add("warnings", ToolContext.WarningsJson(outcome.Warnings));
                    };
                });
        }

        // ----- Mẫu (như WriteToolSamples.Nc<N>.cs và SchemaSamples.Nc<N>.cs của một đợt thật) -----

        /// <summary>Mẫu ghi: không dựng phần tử nào trước (bộ mẫu chạy trong mọi test gọi WriteToolSamples.Create).</summary>
        [WriteToolSampleSet]
        internal static Dictionary<string, string> DemoWriteSamples(FakeRevit revit) => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [PlaceMarkers] = "{\"level\":\"Level 1\",\"points\":[{\"x_mm\":100,\"y_mm\":200}]}",
            [PlaceScopedMarker] = "{\"level\":\"Level 1\",\"points\":[{\"x_mm\":300,\"y_mm\":400}]}",
        };

        [SchemaSampleSet]
        internal static Dictionary<string, string> DemoSchemaSamples() => new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ListMarkers] = "{\"limit\":5}",
            [PlaceMarkers] = "{\"level\":\"Level 1\",\"points\":[{\"x_mm\":100,\"y_mm\":200}]}",
            [PlaceScopedMarker] = "{\"level\":\"Level 1\",\"points\":[{\"x_mm\":300,\"y_mm\":400}]}",
            [Unsampled] = "{\"level\":\"Level 1\",\"points\":[{\"x_mm\":0,\"y_mm\":0}]}",
        };
    }
}
