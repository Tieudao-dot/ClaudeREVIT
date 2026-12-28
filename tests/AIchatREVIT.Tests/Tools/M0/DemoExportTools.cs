using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Json;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools.M0
{
    /// <summary>
    /// Đợt nâng cấp 2 (M0): NHÓM LỆNH XUẤT THỬ, chỉ có trong test (không vào <c>src/</c>, không vào danh mục thật). Viết đúng
    /// cách <c>docs/nang-cap-2/cho-cam-m.md</c> dặn lệnh xuất của M2 làm: chọn thư mục bằng <c>context.Exports.Plan</c> (chưa tạo
    /// gì), dựng ý định bằng <see cref="WriteIntent.ForExport"/>, tạo thư mục và đặt tên file bên trong <c>context.Write</c> (sau cổng
    /// an toàn). Thao tác xuất giả khai ở <see cref="IDemoExportWriter"/> (lệnh thật khai trong <c>IRevitWriter</c>).
    /// Không có <c>[WriteToolSampleSet]</c>: bộ mẫu chung chỉ gom lệnh của danh mục thật và nhóm thử N0.
    /// </summary>
    internal static class DemoExportTools
    {
        public const string Sheets = "export_demo_sheets";
        public const string Ifc = "export_demo_ifc";
        public const string WriteInside = "export_demo_write_inside";

        /// <summary>Số trong test (lệnh thật để ở <c>ToolLimits.M2.cs</c>).</summary>
        public const int MaxSheets = 60;

        public static readonly IToolGroup Group = new ToolGroup(
            "m0-demo-export",
            new ToolEntry(Sheets, "Xuất sheet (thử)", CreateSheets),
            new ToolEntry(Ifc, "Xuất IFC (thử)", CreateIfc),
            new ToolEntry(WriteInside, "Xuất mà ghi mô hình (thử)", CreateWriteInside));

        public static IReadOnlyList<ToolSpec> Catalog() => ToolCatalog.Create(ToolGroups.All.Concat(new[] { Group }));

        public static string SheetsArgs(int count, string prefix = "A") =>
            "{\"names\":[" + string.Join(",", Enumerable.Range(1, count).Select(i => "\"" + prefix + i + "\"")) + "]}";

        private static ToolSpec CreateSheets() => new ToolSpec(
            Sheets,
            "Test-only tool: export sheets by name to PDF files in a new folder under Documents. The add-in picks the folder.",
            new ObjectSchema()
                .Required("names", new ArraySchema("Sheet names.", new StringSchema("Sheet name.", 1, ToolLimits.MaxNameLength), 1, MaxSheets)),
            writes: true,
            destructive: false,
            prepare: args =>
            {
                List<string> names = args["names"].Items.Select(i => i.AsString!).ToList();
                return context =>
                {
                    ExportFolder folder = context.Exports.Plan(context.Backend.GetModelInfo().Title);
                    WriteIntent intent = WriteIntent.ForExport(Sheets, names.Count, names.Count + " sheet (thử)", "PDF", folder.DisplayPath);
                    WriteOutcome<List<string>> outcome = context.Write(intent, writer =>
                    {
                        folder.Create();
                        return names.Select(n => ((IDemoExportWriter)writer).ExportDemoFile(folder.FilePath(n, ".pdf"))).ToList();
                    });
                    return Result(folder, outcome.Value);
                };
            });

        private static ToolSpec CreateIfc() => new ToolSpec(
            Ifc,
            "Test-only tool: export the whole model to one IFC file in a new folder under Documents.",
            new ObjectSchema(),
            writes: true,
            destructive: false,
            prepare: args => context =>
            {
                ExportFolder folder = context.Exports.Plan(context.Backend.GetModelInfo().Title);
                WriteIntent intent = WriteIntent.ForExport(Ifc, 1, "mô hình (thử)", "IFC", folder.DisplayPath, WriteScope.ExportTemporaryTransaction);
                WriteOutcome<string> outcome = context.Write(intent, writer =>
                {
                    folder.Create();
                    return ((IDemoExportWriter)writer).ExportDemoIfc(folder.FilePath(context.Backend.GetModelInfo().Title, ".ifc"));
                });
                return Result(folder, new[] { outcome.Value });
            });

        private static ToolSpec CreateWriteInside() => new ToolSpec(
            WriteInside,
            "Test-only tool: an export that wrongly tries to change the model (must fail).",
            new ObjectSchema(),
            writes: true,
            destructive: false,
            prepare: args => context =>
            {
                ExportFolder folder = context.Exports.Plan("Project1");
                WriteIntent intent = WriteIntent.ForExport(WriteInside, 1, "mô hình (thử)", "PDF", folder.DisplayPath);
                context.Write(intent, writer =>
                {
                    folder.Create();
                    ((IDemoExportWriter)writer).DemoWriteDuringExport();
                    return true;
                });
                return JsonValue.NewObject();
            });

        private static JsonValue Result(ExportFolder folder, IEnumerable<string> files)
        {
            JsonValue names = JsonValue.NewArray();
            foreach (string file in files)
            {
                names.Append(JsonValue.From(System.IO.Path.GetFileName(file)));
            }

            return JsonValue.NewObject().Add("folder", folder.DisplayPath).Add("files", names);
        }
    }

    /// <summary>Thao tác xuất giả của nhóm thử (lệnh thật khai trong <c>IRevitWriter</c> ở <c>Backend.M2.cs</c>).</summary>
    internal interface IDemoExportWriter
    {
        string ExportDemoFile(string path);

        string ExportDemoIfc(string path);

        void DemoWriteDuringExport();
    }
}

namespace AIchatREVIT.Tests.Tools
{
    using AIchatREVIT.Tests.Tools.M0;
    using AIchatREVIT.Tools.Core;

    /// <summary>Đợt nâng cấp 2 (M0): phần giả của nhóm xuất thử, viết như <c>FakeRevit.M2.cs</c> của lệnh xuất thật.</summary>
    internal sealed partial class FakeRevit : IDemoExportWriter
    {
        public string ExportDemoFile(string path) => ExportOp(WriteScope.Export, path);

        public string ExportDemoIfc(string path) => ExportOp(WriteScope.ExportTemporaryTransaction, path);

        /// <summary>Lệnh xuất mà đụng tới mô hình: <see cref="WriteOp"/> phải ném lỗi.</summary>
        public void DemoWriteDuringExport() => WriteOp();
    }
}
