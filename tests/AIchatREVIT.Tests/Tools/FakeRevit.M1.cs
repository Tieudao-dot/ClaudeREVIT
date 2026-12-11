using System;
using System.Collections.Generic;
using System.Linq;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Đợt nâng cấp 2, bước M1: phần giả của sửa hàng loạt và đánh số (cài phần <see cref="IRevitBackend"/> / <see cref="IRevitWriter"/>
    /// khai ở <c>Backend.M1.cs</c>). Đọc gọi <c>Touch</c> đầu tiên, ghi gọi <c>WriteOp</c> đầu tiên.
    /// <para>
    /// Nhóm theo tên nhóm Revit (<see cref="M1CategoryOf"/>); tường có loại họ "Curtain Wall" là tường kính. Loại của phần tử:
    /// <see cref="FakeElement.TypeId"/>, không có thì loại có tên đầy đủ trùng <see cref="FakeElement.Name"/>. Thông số của loại ở
    /// <see cref="M1TypeParams"/>. Số hiện có: phòng ở <c>Extra["nc1.number"]</c> (như N1), phần tử khác ở thông số "Mark".
    /// </para>
    /// <para>
    /// Cờ cho test (đặt trong <see cref="FakeElement.Extra"/>): <c>m1.group</c> (phần tử trong group), <c>m1.toRoom</c> /
    /// <c>m1.fromRoom</c> (id phòng giả của cửa), <c>m1.dup.&lt;tên&gt;</c> (số thông số cùng tên, giả thông số dùng chung trùng tên).
    /// </para>
    /// </summary>
    internal sealed partial class FakeRevit
    {
        public const string M1GroupKey = "m1.group";
        public const string M1ToRoomKey = "m1.toRoom";
        public const string M1FromRoomKey = "m1.fromRoom";
        public const string M1DuplicatePrefix = "m1.dup.";

        /// <summary>Thông số của loại, theo id loại (giả thông số type trong Revit).</summary>
        public Dictionary<long, Dictionary<string, FakeParam>> M1TypeParams { get; } = new Dictionary<long, Dictionary<string, FakeParam>>();

        public IReadOnlyList<M1Element> M1ListElements(M1Category category, IReadOnlyList<string> parameterNames)
        {
            Touch("M1ListElements");
            return _elements.Where(e => M1CategoryOf(e) == category).Select(e => M1Read(e, parameterNames)).ToList();
        }

        public IReadOnlyList<M1Element?> M1DescribeElements(IReadOnlyList<long> ids, IReadOnlyList<string> parameterNames)
        {
            Touch("M1DescribeElements");
            return ids.Select(id => Find(id) is FakeElement e ? M1Read(e, parameterNames) : null).ToList();
        }

        public M1ParameterNames M1ParameterNamesOf(long elementId)
        {
            Touch("M1ParameterNamesOf");
            FakeElement element = Find(elementId) ?? throw new ToolException("Element " + elementId + " does not exist in the model.");
            TypeInfo? type = M1TypeFor(element);
            IReadOnlyList<string> typeNames = type != null && M1TypeParams.TryGetValue(type.Id, out Dictionary<string, FakeParam>? p)
                ? p.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList()
                : new List<string>();
            return new M1ParameterNames(element.Params.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList(), typeNames);
        }

        public IReadOnlyList<M1TypeOption> M1ValidTypes(IReadOnlyList<long> ids)
        {
            Touch("M1ValidTypes");
            return M1Valid(ids).Select(t => new M1TypeOption(t.Id, t.FamilyName, t.TypeName)).ToList();
        }

        public IReadOnlyList<M1Replacement> M1ChangeTypes(IReadOnlyList<long> ids, long typeId)
        {
            WriteOp();
            if (!M1Valid(ids).Any(t => t.Id == typeId))
            {
                throw new ToolException("Revit giả: loại " + typeId + " không hợp lệ cho các phần tử này.");
            }

            TypeInfo type = Types.First(t => t.Id == typeId);
            foreach (long id in ids)
            {
                FakeElement element = Find(id)!;
                if (element.Extra.ContainsKey(M1GroupKey))
                {
                    throw new ToolException("Revit giả: phần tử " + id + " trong group.");
                }

                element.TypeId = type.Id;
                element.Name = type.FullName;
            }

            return new M1Replacement[0];
        }

        public string M1SetNumber(long elementId, string number)
        {
            WriteOp();
            FakeElement element = Find(elementId) ?? throw new ToolException("Element " + elementId + " does not exist in the model.");
            if (element.Category == Nc1RoomCategory)
            {
                element.Extra["nc1.number"] = number;
                return number;
            }

            if (element.Params.TryGetValue("Mark", out FakeParam? mark) && mark.ReadOnly)
            {
                throw new ToolException("Revit giả: Mark chỉ đọc.");
            }

            element.Params["Mark"] = new FakeParam(ParameterKind.Text, false, number);
            return number;
        }

        /// <summary>Nhóm M1 của phần tử giả (như <c>M1KindOf</c> của Revit thật).</summary>
        public M1Category? M1CategoryOf(FakeElement element)
        {
            if (element.IsType)
            {
                return null;
            }

            switch (element.Category)
            {
                case "Walls":
                    TypeInfo? type = M1TypeFor(element);
                    return type != null && (type.Kind == TypeKind.CurtainWall || type.FamilyName == "Curtain Wall") ? M1Category.CurtainWall : M1Category.Wall;
                case "Floors": return M1Category.Floor;
                case "Ceilings": return M1Category.Ceiling;
                case "Roofs": return M1Category.Roof;
                case "Columns":
                case "Structural Columns": return M1Category.Column;
                case "Structural Framing": return M1Category.Beam;
                case "Doors": return M1Category.Door;
                case "Windows": return M1Category.Window;
                case Nc1RoomCategory: return M1Category.Room;
                case "Stairs": return M1Category.Stairs;
                case "Railings": return M1Category.Railing;
                case "Levels":
                case "Grids": return null;
                default: return element.InListElements ? M1Category.Family : (M1Category?)null;
            }
        }

        /// <summary>
        /// Thêm cửa đi / cửa sổ / phần tử đặt bằng điểm (mm) cho test M1, có thông số "Mark" (rỗng nếu <paramref name="mark"/> null),
        /// "Comments", và với cửa sổ "Sill Height" 900 mm.
        /// </summary>
        public FakeElement M1AddInstance(string category, long typeId, long levelId, XY pointMm, string? mark = null)
        {
            TypeInfo type = Types.First(t => t.Id == typeId);
            XY point = new XY(Mm(pointMm.X), Mm(pointMm.Y));
            FakeElement element = AddElement(category, type.FullName, levelId, point, point, typeId: typeId);
            element.Params["Mark"] = new FakeParam(ParameterKind.Text, false, mark);
            element.Params["Comments"] = new FakeParam(ParameterKind.Text, false, null);
            if (category == "Windows")
            {
                element.Params["Sill Height"] = new FakeParam(ParameterKind.Length, false, Mm(900));
            }

            return element;
        }

        private TypeInfo? M1TypeFor(FakeElement element)
        {
            if (element.TypeId.HasValue)
            {
                return Types.FirstOrDefault(t => t.Id == element.TypeId.Value);
            }

            return Types.FirstOrDefault(t => t.FullName == element.Name && t.Category == element.Category)
                ?? Types.FirstOrDefault(t => t.FullName == element.Name);
        }

        /// <summary>Loại gán được cho cả tập: mọi phần tử có loại và cùng một nhóm Revit; rỗng nếu không.</summary>
        private List<TypeInfo> M1Valid(IReadOnlyList<long> ids)
        {
            List<FakeElement?> elements = ids.Select(Find).ToList();
            if (elements.Count == 0 || elements.Any(e => e == null || e.IsType || M1TypeFor(e) == null))
            {
                return new List<TypeInfo>();
            }

            List<string> categories = elements.Select(e => e!.Category).Distinct(StringComparer.Ordinal).ToList();
            if (categories.Count != 1)
            {
                return new List<TypeInfo>();
            }

            List<TypeKind> kinds = elements.Select(e => M1TypeFor(e!)!.Kind).Distinct().ToList();
            bool walls = kinds.All(k => k == TypeKind.Wall || k == TypeKind.CurtainWall);
            return Types.Where(t => t.Category == categories[0] && (walls ? t.Kind == TypeKind.Wall || t.Kind == TypeKind.CurtainWall : kinds.Contains(t.Kind))).ToList();
        }

        private M1Element M1Read(FakeElement e, IReadOnlyList<string> parameterNames)
        {
            TypeInfo? type = M1TypeFor(e);
            var result = new M1Element(e.Id, e.Category, e.Name)
            {
                Kind = M1CategoryOf(e),
                IsType = e.IsType,
                TypeId = type?.Id,
                TypeName = type?.TypeName,
                InGroup = e.Extra.ContainsKey(M1GroupKey),
                LevelId = e.LevelId,
                LevelName = e.LevelId.HasValue ? Levels.FirstOrDefault(l => l.Id == e.LevelId.Value)?.Name : null,
                Z = Lv1L1ZOf(e),
            };
            if (e.Category == Nc1RoomCategory)
            {
                result.Number = M1Text(e.Extra.TryGetValue("nc1.number", out object? n) ? n as string : null);
                result.Point = e.Extra.ContainsKey("nc1.unplaced") ? (XY?)null : e.Start;
            }
            else
            {
                result.Number = M1Text(e.Params.TryGetValue("Mark", out FakeParam? mark) ? mark.Display() : null);
                result.Point = e.Boundary.Count > 0
                    ? new XY(e.Boundary.Average(p => p.X), e.Boundary.Average(p => p.Y))
                    : new XY((e.Start.X + e.End.X) / 2, (e.Start.Y + e.End.Y) / 2);
            }

            if (result.Kind == M1Category.Door || result.Kind == M1Category.Window)
            {
                long? roomId = (e.Extra.TryGetValue(M1ToRoomKey, out object? to) ? to as long? : null)
                    ?? (e.Extra.TryGetValue(M1FromRoomKey, out object? from) ? from as long? : null);
                FakeElement? room = roomId.HasValue ? Find(roomId.Value) : null;
                result.RoomNumber = room == null ? null : M1Text(room.Extra.TryGetValue("nc1.number", out object? rn) ? rn as string : null);
            }

            Dictionary<string, FakeParam>? typeParams = type != null && M1TypeParams.TryGetValue(type.Id, out Dictionary<string, FakeParam>? tp) ? tp : null;
            foreach (string name in parameterNames)
            {
                M1Parameter? parameter = M1ParameterOf(e, e.Params, name, M1ParameterSource.Instance)
                    ?? (typeParams == null ? null : M1ParameterOf(e, typeParams, name, M1ParameterSource.Type));
                if (parameter != null && !result.Parameters.ContainsKey(name))
                {
                    result.Parameters[name] = parameter;
                }
            }

            return result;
        }

        private static M1Parameter? M1ParameterOf(FakeElement element, Dictionary<string, FakeParam> parameters, string name, M1ParameterSource source)
        {
            string? key = parameters.Keys.FirstOrDefault(k => string.Equals(k, name.Trim(), StringComparison.Ordinal))
                ?? parameters.Keys.FirstOrDefault(k => string.Equals(k, name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (key == null)
            {
                return null;
            }

            FakeParam param = parameters[key];
            int same = element.Extra.TryGetValue(M1DuplicatePrefix + key, out object? count) && count is int c ? c : 1;
            var result = new M1Parameter(key, source, param.Kind, param.ReadOnly, same)
            {
                HasValue = param.Value != null,
                Display = param.Display(),
            };
            switch (param.Value)
            {
                case double number:
                    result.Number = number;
                    break;
                case long integer:
                    result.Integer = integer;
                    break;
                case int small:
                    result.Integer = small;
                    break;
                case string text:
                    result.Text = text;
                    break;
            }

            return result;
        }

        private static string? M1Text(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;
    }
}
