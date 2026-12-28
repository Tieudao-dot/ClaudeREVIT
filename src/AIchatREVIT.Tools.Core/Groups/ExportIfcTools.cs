using System.Collections.Generic;
using System.Diagnostics;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M2: xuất mô hình ra IFC (<c>export_ifc</c>). Thuộc nhóm <c>m2-export</c> (khai ở
    /// <see cref="ExportSheetTools.Group"/>). <c>Document.Export(…, IFCExportOptions)</c> đòi tài liệu đang "modifiable", nên lệnh chạy
    /// trong Transaction tạm của M0 (<see cref="WriteScope.ExportTemporaryTransaction"/>): Revit mở Transaction, xuất, rồi LUÔN huỷ;
    /// mô hình không đổi, không có bước Ctrl+Z. Cổng an toàn luôn hỏi trước khi xuất IFC (Đ1).
    /// </summary>
    internal static class ExportIfcTools
    {
        public const string ExportIfc = "export_ifc";

        /// <summary>Giá trị <c>version</c> Claude gửi → phiên bản IFC, kèm chữ khách thấy.</summary>
        private static readonly IReadOnlyList<KeyValuePair<string, M2IfcVersion>> Versions = new[]
        {
            new KeyValuePair<string, M2IfcVersion>("ifc2x3_cv2", M2IfcVersion.Ifc2x3Cv2),
            new KeyValuePair<string, M2IfcVersion>("ifc4_rv", M2IfcVersion.Ifc4Rv),
            new KeyValuePair<string, M2IfcVersion>("ifc4_dtv", M2IfcVersion.Ifc4Dtv),
        };

        internal static ToolSpec CreateExportIfc()
        {
            var names = new List<string>();
            foreach (KeyValuePair<string, M2IfcVersion> pair in Versions)
            {
                names.Add(pair.Key);
            }

            ObjectSchema schema = new ObjectSchema()
                .Optional("version", new StringSchema("IFC schema.", allowed: names, defaultValue: ToolDefaults.IfcVersion))
                .Optional("view", Schema.Name("3D view name or id: export only what it shows. Omit for the whole model."))
                .Optional("name", Schema.Name("File name, cleaned by the add-in."));

            return new ToolSpec(
                ExportIfc,
                "Export the model to one IFC file in a new folder under Documents\\AIchatREVIT\\Xuat. The user is always asked first; it can take "
                + "minutes. The model is not changed. Returns folder and file.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    string versionName = Args.Str(args, "version") ?? ToolDefaults.IfcVersion;
                    M2IfcVersion version = Parse(versionName);
                    string? viewName = Args.Str(args, "view");
                    string? name = Args.Str(args, "name");
                    return context =>
                    {
                        M2Item? view = viewName == null
                            ? null
                            : M2Lookup.View(context.Backend.GetNc3Views(), viewName, "view", new[] { Nc3ViewKind.ThreeD }, "3D view",
                                "Call list_views kind=3d to see 3D views, or omit view to export the whole model.");
                        string project = context.Backend.GetModelInfo().Title;
                        ExportFolder folder = context.Exports.Plan(project);
                        M2Files.CheckFolderLength(folder, ".ifc");
                        string what = view == null ? "mô hình" : "phần thấy trong view 3D \"" + view.Label + "\"";
                        WriteIntent intent = WriteIntent.ForExport(ExportIfc, 1, what, "IFC (" + Display(version) + ")", folder.DisplayPath,
                            WriteScope.ExportTemporaryTransaction);

                        var clock = new Stopwatch(); // bước test M2: chỉ tính lúc Revit xuất, không tính lúc khách đọc hộp hỏi
                        var files = new List<string>();
                        var failed = new List<string>();
                        var incomplete = new List<string>();
                        WriteOutcome<bool> outcome = context.Write(intent, writer =>
                        {
                            clock.Start();
                            folder.Create();
                            using ExportHold hold = folder.Hold();
                            string stem = M2Files.Stem(folder, name ?? project, ".ifc");
                            ExportSheetTools.ExportOne(folder, stem, ".ifc", files, failed, view?.Label ?? project,
                                fileName => writer.ExportM2Ifc(hold.RevitFolder, fileName, version, view?.Id), hold, incomplete);
                            return true;
                        });

                        if (files.Count == 0)
                        {
                            throw new ToolException("Revit did not write the IFC file. The empty export folder is " + folder.DisplayPath + ". Ask the user to try "
                                + "File > Export > IFC by hand to see Revit's message. " + ExportErrors.WhileHeld(string.Empty).Trim());
                        }

                        return ExportSheetTools.ExportResult(folder, "IFC", files, failed, outcome.Warnings, clock.Elapsed, incomplete).Add("version", versionName);
                    };
                });
        }

        private static M2IfcVersion Parse(string name)
        {
            foreach (KeyValuePair<string, M2IfcVersion> pair in Versions)
            {
                if (pair.Key == name)
                {
                    return pair.Value;
                }
            }

            throw new ToolException("Unknown IFC version \"" + name + "\". Use ifc2x3_cv2, ifc4_rv or ifc4_dtv.");
        }

        private static string Display(M2IfcVersion version)
        {
            switch (version)
            {
                case M2IfcVersion.Ifc4Rv: return "IFC4 Reference View";
                case M2IfcVersion.Ifc4Dtv: return "IFC4 Design Transfer View";
                default: return "IFC2x3 Coordination View 2.0";
            }
        }
    }
}
