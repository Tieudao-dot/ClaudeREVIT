using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Những gì một lệnh có khi chạy trên luồng chính: backend Revit, đơn vị, cổng an toàn.</summary>
    public sealed class ToolContext
    {
        private IReadOnlyList<LevelInfo>? _levels;

        public ToolContext(IRevitBackend backend, ISafetyGate gate)
        {
            Backend = backend ?? throw new ArgumentNullException(nameof(backend));
            Gate = gate ?? throw new ArgumentNullException(nameof(gate));
        }

        public IRevitBackend Backend { get; }

        public ISafetyGate Gate { get; }

        public IUnitConverter Units => Backend.Units;

        public IReadOnlyList<LevelInfo> Levels => _levels ?? (_levels = Backend.GetLevels().OrderBy(l => l.Elevation).ToList());

        /// <summary>Lệnh ghi gần nhất của ngữ cảnh này (để nhật ký ghi số phần tử), hoặc null nếu lệnh chưa ghi gì.</summary>
        public WriteIntent? LastIntent { get; private set; }

        /// <summary>
        /// Đường ghi duy nhất của các lệnh, theo thứ tự: (1) phần tử đã có mà lệnh sửa / xoá phải sửa được (workshared: không
        /// do người khác giữ); (2) hỏi cổng an toàn (xoá, quá ngưỡng số phần tử thì người dùng xác nhận); (3) chạy trong đúng một
        /// Transaction tên theo lệnh. Bị chặn ở (1) hoặc (2) thì ném <see cref="SafetyRefusalException"/> trước khi mở
        /// Transaction: mô hình không đổi.
        /// </summary>
        public WriteOutcome<T> Write<T>(WriteIntent intent, Func<IRevitWriter, T> work)
        {
            if (intent == null)
            {
                throw new ArgumentNullException(nameof(intent));
            }

            LastIntent = intent;
            if (intent.ElementIds.Count > 0)
            {
                string? problem = Backend.ElementsProblem(intent.ElementIds);
                if (problem != null)
                {
                    throw new SafetyRefusalException(problem, declinedByUser: false);
                }
            }

            SafetyDecision decision = Gate.Review(intent);
            if (!decision.Allowed)
            {
                throw new SafetyRefusalException(decision.Reason ?? ToolErrors.WriteRefused, decision.DeclinedByUser);
            }

            return Backend.RunWrite(intent.ToolName, work);
        }

        public LevelInfo FindLevel(string name, string path)
        {
            string wanted = name.Trim();
            LevelInfo? level = Levels.FirstOrDefault(l => string.Equals(l.Name, wanted, StringComparison.OrdinalIgnoreCase));
            if (level == null)
            {
                IEnumerable<string> available = Levels.Select(l => l.Name + " (" + Text(Mm(l.Elevation)) + " mm)");
                throw new ToolException(path + ": " + ToolErrors.NotFound("level", wanted, available) + " Call list_levels to see all levels.");
            }

            return level;
        }

        /// <summary>Tầng ngay trên <paramref name="level"/> (cao độ lớn hơn), hoặc null.</summary>
        public LevelInfo? LevelAbove(LevelInfo level) =>
            Levels.Where(l => l.Elevation > level.Elevation + Units.Mm(ToolLimits.PointToleranceMm)).OrderBy(l => l.Elevation).FirstOrDefault();

        /// <summary>
        /// Tìm loại theo tên: đúng "Family: Type", hoặc đúng tên loại nếu chỉ một loại mang tên đó (không phân biệt hoa thường).
        /// Không có tên thì dùng loại mặc định của dự án (nếu có).
        /// </summary>
        public TypeInfo FindType(TypeKind kind, string? name, string path, string listHint)
        {
            IReadOnlyList<TypeInfo> types = Backend.GetTypes(kind);
            string what = KindName(kind);
            if (string.IsNullOrWhiteSpace(name))
            {
                long? defaultId = Backend.GetDefaultTypeId(kind);
                TypeInfo? fallback = defaultId.HasValue ? types.FirstOrDefault(t => t.Id == defaultId.Value) : null;
                if (fallback == null)
                {
                    throw new ToolException(path + ": no " + what + " was given and the project has no default " + what + ". "
                        + (types.Count == 0 ? "The project has no " + what + " loaded." : "Available: " + ToolErrors.ListNames(types.Select(t => t.FullName).ToList()) + "."));
                }

                return fallback;
            }

            string wanted = name!.Trim();
            List<TypeInfo> exact = types.Where(t => string.Equals(t.FullName, wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            if (exact.Count == 1)
            {
                return exact[0];
            }

            List<TypeInfo> byTypeName = exact.Count > 1 ? exact : types.Where(t => string.Equals(t.TypeName, wanted, StringComparison.OrdinalIgnoreCase)).ToList();
            if (byTypeName.Count == 1)
            {
                return byTypeName[0];
            }

            if (byTypeName.Count > 1)
            {
                throw new ToolException(path + ": " + ToolErrors.Ambiguous(what, wanted, byTypeName.Select(t => t.FullName)) + " Nothing was changed.");
            }

            if (types.Count == 0)
            {
                throw new ToolException(path + ": the project has no " + what + " loaded. Ask the user to load one in Revit (Insert > Load Family). Nothing was changed.");
            }

            throw new ToolException(path + ": " + ToolErrors.NotFound(what, wanted, types.Select(t => t.FullName)) + " " + listHint + " Nothing was changed.");
        }

        public static string KindName(TypeKind kind)
        {
            switch (kind)
            {
                case TypeKind.Wall: return "wall type";
                case TypeKind.Floor: return "floor type";
                case TypeKind.Column: return "column type";
                case TypeKind.Door: return "door type";
                case TypeKind.Window: return "window type";
                default: return "family type";
            }
        }

        public double Mm(double internalValue) => Units.ToMm(internalValue);

        public static string Text(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        /// <summary>Số mm (đã làm tròn) ra JSON.</summary>
        public JsonValue MmJson(double internalValue) => JsonValue.From(Units.ToMm(internalValue));

        public static JsonValue WarningsJson(IReadOnlyList<string> warnings) => JsonValue.ArrayOf(warnings);
    }
}
