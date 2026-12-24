using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using AIchatREVIT.Tools.Core;

namespace AIchatREVIT.Tests.Tools
{
    /// <summary>
    /// Bộ đổi đơn vị giả với hệ số lạ (1 mm = 0,004 đơn vị nội bộ…): số nào không đi qua bộ đổi thì test thấy ngay vì sai
    /// hẳn. Hệ số thật (feet) chỉ Revit biết; mã không được tự viết.
    /// </summary>
    internal sealed class FakeUnits : IUnitConverter
    {
        public const double Length = 0.004;
        public const double Angle = 0.02;
        /// <summary>Như Revit: đơn vị diện tích nội bộ = (đơn vị dài nội bộ)², nên 1 m² = 10⁶ mm² × 0,004² = 16.</summary>
        public const double Area = 16;

        /// <summary>1 m³ = 10⁹ mm³ × 0,004³ = 64.</summary>
        public const double Volume = 64;

        public int Calls { get; private set; }

        public double ToInternal(double value, Quantity quantity)
        {
            Calls++;
            return value * Factor(quantity);
        }

        public double FromInternal(double value, Quantity quantity)
        {
            Calls++;
            return value / Factor(quantity);
        }

        private static double Factor(Quantity quantity)
        {
            switch (quantity)
            {
                case Quantity.Length: return Length;
                case Quantity.Angle: return Angle;
                case Quantity.Area: return Area;
                default: return Volume;
            }
        }
    }

    internal sealed class FakeParam
    {
        public FakeParam(ParameterKind kind, bool readOnly, object? value)
        {
            Kind = kind;
            ReadOnly = readOnly;
            Value = value;
        }

        public ParameterKind Kind { get; }

        public bool ReadOnly { get; }

        public object? Value { get; set; }

        public FakeParam Clone() => new FakeParam(Kind, ReadOnly, Value);

        public string? Display() => Value == null ? null : Convert.ToString(Value, CultureInfo.InvariantCulture);
    }

    internal sealed class FakeElement
    {
        public long Id { get; set; }

        public string Category { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public long? LevelId { get; set; }

        public long? HostId { get; set; }

        public long? TopLevelId { get; set; }

        /// <summary>Phần tử là một loại (type), như WallType trong Revit.</summary>
        public bool IsType { get; set; }

        /// <summary>Id loại của phần tử (xoá loại thì xoá theo mọi phần tử dùng nó).</summary>
        public long? TypeId { get; set; }

        public XY Start { get; set; }

        public XY End { get; set; }

        public double Value { get; set; }

        /// <summary>Bước test tổng thể: độ dời theo phương đứng (move / copy với dz), đơn vị nội bộ.</summary>
        public double Z { get; set; }

        /// <summary>Bước test tổng thể: phần tử bị ghim (Pin), không dời được.</summary>
        public bool Pinned { get; set; }

        public List<XY> Boundary { get; set; } = new List<XY>();

        public Dictionary<string, FakeParam> Params { get; set; } = new Dictionary<string, FakeParam>(StringComparer.Ordinal);

        /// <summary>
        /// Đợt nâng cấp N0, kho phần tử chung: thuộc tính tuỳ ý của phần tử giả mà các đợt nâng cấp cần (góc xoay, diện tích
        /// phòng, kiểu view, số bậc thang…), khoá đặt tên có tiền tố đợt nếu dễ trùng (vd "nc1.area"). Giá trị nên là kiểu bất
        /// biến (số, chữ, bool, <see cref="XY"/>): bản sao cho hoàn tác chỉ chép nông. Có trong <see cref="FakeRevit.Fingerprint"/>.
        /// </summary>
        public Dictionary<string, object?> Extra { get; set; } = new Dictionary<string, object?>(StringComparer.Ordinal);

        /// <summary>
        /// Đợt nâng cấp N0: phần tử có hiện trong <c>list_elements</c> không. Mặc định có (như trước N0); đặt false cho phần tử
        /// Revit thật không liệt kê ở nhóm nào của lệnh đó (phòng, view, sheet, kích thước, tag…), để Revit giả không xếp nhầm
        /// chúng vào nhóm "family".
        /// </summary>
        public bool InListElements { get; set; } = true;

        public FakeElement Clone()
        {
            var copy = (FakeElement)MemberwiseClone();
            copy.Boundary = new List<XY>(Boundary);
            copy.Params = Params.ToDictionary(p => p.Key, p => p.Value.Clone(), StringComparer.Ordinal);
            copy.Extra = new Dictionary<string, object?>(Extra, StringComparer.Ordinal);
            return copy;
        }
    }

    /// <summary>
    /// Revit giả trong bộ nhớ: đủ để chạy 16 lệnh, đếm Transaction, giả rollback, giả lỗi giữa chừng, và kiểm mọi lời gọi
    /// "Revit API" diễn ra trên đúng một luồng (luồng chính giả).
    /// <para>
    /// Đợt nâng cấp N0: lớp chia nhiều file (<c>partial</c>). File này giữ phần có từ trước; <c>FakeRevit.Kho.cs</c> là kho phần
    /// tử chung (thêm phần tử, loại, id mới) mà mọi đợt dùng; đợt nâng cấp N&lt;N&gt; viết hành vi giả của lệnh mới ở
    /// <c>FakeRevit.Nc&lt;N&gt;.cs</c> (cài phần <see cref="IRevitBackend"/> / <see cref="IRevitWriter"/> đợt đó khai ở
    /// <c>Backend.Nc&lt;N&gt;.cs</c>). Thao tác ghi giả gọi <see cref="WriteOp"/> đầu tiên (kiểm đang trong Transaction, giả lỗi
    /// giữa chừng); mọi phần tử nằm trong một danh sách chung nên hoàn tác, rollback và <see cref="Fingerprint"/> tự đúng.
    /// </para>
    /// </summary>
    internal sealed partial class FakeRevit : IRevitBackend, IRevitWriter
    {
        private readonly List<FakeElement> _elements = new List<FakeElement>();
        private long _nextId = 100000;
        private int _writeOps;
        private bool _inTransaction;

        /// <summary>Đợt nâng cấp 2 (M0): lệnh xuất đang chạy theo cách mở này (null = không có lệnh xuất nào đang chạy).</summary>
        private WriteScope? _exportScope;

        private string? _exportBaseFolder;

        /// <summary>Bước test giai đoạn 4: đang có Transaction mở (để kiểm cổng được hỏi TRƯỚC khi mở Transaction).</summary>
        public bool InTransaction => _inTransaction;

        public FakeRevit()
        {
            Levels.Add(new LevelInfo(1, "Level 1", 0));
            Levels.Add(new LevelInfo(2, "Level 2", Units.ToInternal(4000, Quantity.Length)));
            Types.Add(new TypeInfo(1001, TypeKind.Wall, "Basic Wall", "Generic - 200mm", "Walls") { Thickness = Mm(200) });
            Types.Add(new TypeInfo(1002, TypeKind.Wall, "Basic Wall", "Exterior - Brick", "Walls") { Thickness = Mm(300) });
            Types.Add(new TypeInfo(1003, TypeKind.Wall, "Curtain Wall", "Generic - 200mm", "Walls"));
            Types.Add(new TypeInfo(2001, TypeKind.Floor, "Floor", "Generic 150mm", "Floors") { Thickness = Mm(150) });
            Types.Add(new TypeInfo(3001, TypeKind.Column, "M_Concrete-Rectangular-Column", "300 x 450mm", "Structural Columns") { IsStructural = true, Placement = PlacementKind.TwoLevels });
            Types.Add(new TypeInfo(3002, TypeKind.Column, "M_Rectangular Column", "457 x 457mm", "Columns") { Placement = PlacementKind.TwoLevels });
            Types.Add(new TypeInfo(4001, TypeKind.Door, "M_Single-Flush", "0915 x 2134mm", "Doors") { Placement = PlacementKind.Hosted });
            Types.Add(new TypeInfo(5001, TypeKind.Window, "M_Fixed", "0915 x 1220mm", "Windows") { Placement = PlacementKind.Hosted });
            Types.Add(new TypeInfo(6001, TypeKind.Family, "M_Table", "1525 x 762mm", "Furniture") { Placement = PlacementKind.OneLevel });
            Types.Add(new TypeInfo(6002, TypeKind.Family, "M_Wall Lamp", "Standard", "Lighting Fixtures") { Placement = PlacementKind.Hosted });
            DefaultTypes[TypeKind.Wall] = 1001;
            DefaultTypes[TypeKind.Floor] = 2001;
            AddUpgradeTypes();
            AddLv1L1Types();
        }

        public FakeUnits FakeUnits { get; } = new FakeUnits();

        public IUnitConverter Units => FakeUnits;

        public List<LevelInfo> Levels { get; } = new List<LevelInfo>();

        public List<string> GridNames { get; } = new List<string>();

        public List<TypeInfo> Types { get; } = new List<TypeInfo>();

        public Dictionary<TypeKind, long> DefaultTypes { get; } = new Dictionary<TypeKind, long>();

        public List<long> Selection { get; } = new List<long>();

        public IReadOnlyList<FakeElement> Elements => _elements;

        /// <summary>Lý do không làm được (NoDocument…); null = tài liệu bình thường.</summary>
        public string? Problem { get; set; }

        public bool ProblemOnlyForWrite { get; set; }

        private static int _documents;

        /// <summary>Mỗi Revit giả là một tài liệu riêng.</summary>
        public string? DocumentKey { get; } = "doc:fake" + Interlocked.Increment(ref _documents);

        /// <summary>Tài liệu khách đang xem; null = chính tài liệu này.</summary>
        public Func<string?>? Viewing { get; set; }

        public string? DocumentTitle => ModelTitle;

        public string? ActiveDocumentKey => Viewing != null ? Viewing() : DocumentKey;

        /// <summary>Tên các Transaction đã commit.</summary>
        public List<string> Committed { get; } = new List<string>();

        /// <summary>Đợt nâng cấp N0: cách mở bước hoàn tác của từng lần commit, cùng thứ tự với <see cref="Committed"/>.</summary>
        public List<WriteScope> CommittedScopes { get; } = new List<WriteScope>();

        public List<string> RolledBack { get; } = new List<string>();

        /// <summary>Thao tác ghi thứ mấy (đếm từ 1, trong một Transaction) thì ném lỗi Revit giả.</summary>
        public int? FailAtWrite { get; set; }

        public bool FailWithUnexpected { get; set; }

        /// <summary>Lỗi S12: lỗi bất ngờ ném ra từ "trong Revit" ở lần ghi <see cref="FailAtWrite"/>, hay ở lần đọc tên <see cref="UnexpectedReadCall"/>.</summary>
        public Exception? UnexpectedError { get; set; }

        public Exception? UnexpectedReadError { get; set; }

        public string UnexpectedReadCall { get; set; } = string.Empty;

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void RevitNativeThrows(Exception error) => throw error;

        public List<string> WarningsToReport { get; } = new List<string>();

        /// <summary>Luồng chính giả: mọi lời gọi phải ở luồng này (null = không kiểm).</summary>
        public Thread? MainThread { get; set; }

        public List<string> WrongThreadCalls { get; } = new List<string>();

        public int Reads { get; private set; }

        public double Mm(double mm) => Units.ToInternal(mm, Quantity.Length);

        public string? DocumentProblem(bool forWrite)
        {
            Touch("DocumentProblem");
            return ProblemOnlyForWrite && !forWrite ? null : Problem;
        }

        /// <summary>Bước test M0: tên dự án Revit giả trả trong <see cref="GetModelInfo"/> (test thư mục xuất đặt tên độc).</summary>
        public string ModelTitle { get; set; } = "Project1";

        public ModelInfo GetModelInfo()
        {
            Touch("GetModelInfo");
            var info = new ModelInfo { Title = ModelTitle, RevitVersion = "2025", ActiveViewName = "Level 1", ActiveViewType = "FloorPlan", ActiveViewLevel = "Level 1" };
            info.Counts["walls"] = _elements.Count(e => e.Category == "Walls");
            info.Counts["levels"] = Levels.Count;
            return info;
        }

        public IReadOnlyList<LevelInfo> GetLevels()
        {
            Touch("GetLevels");
            return Levels.ToList();
        }

        public IReadOnlyList<string> GetGridNames()
        {
            Touch("GetGridNames");
            return GridNames.ToList();
        }

        public IReadOnlyList<TypeInfo> GetTypes(TypeKind kind)
        {
            Touch("GetTypes");
            return Types.Where(t => t.Kind == kind).ToList();
        }

        public long? GetDefaultTypeId(TypeKind kind)
        {
            Touch("GetDefaultTypeId");
            return DefaultTypes.TryGetValue(kind, out long id) ? id : (long?)null;
        }

        public IReadOnlyList<ElementInfo> GetSelection(int limit, out int total)
        {
            Touch("GetSelection");
            total = Selection.Count;
            return Selection.Take(limit).Select(id => Describe(Find(id)!)).ToList();
        }

        public IReadOnlyList<ElementInfo?> DescribeElements(IReadOnlyList<long> ids, bool withDependents = false)
        {
            Touch("DescribeElements");
            return ids.Select(id =>
            {
                if (!(Find(id) is FakeElement e))
                {
                    return null;
                }

                ElementInfo info = Describe(e);
                if (withDependents)
                {
                    info.DependentIds = Dependents(new HashSet<long> { id }).Where(d => d != id).ToList();
                }

                return info;
            }).ToList();
        }

        public ParameterInfo DescribeParameter(long elementId, string parameterName)
        {
            Touch("DescribeParameter");
            FakeElement element = Find(elementId) ?? throw new ToolException("Element " + elementId + " does not exist in the model.");
            if (!element.Params.TryGetValue(parameterName, out FakeParam? param))
            {
                throw new ToolException(ToolErrors.NotFound("editable instance parameter", parameterName, element.Params.Keys));
            }

            return new ParameterInfo(parameterName, param.Kind, param.ReadOnly, param.Display());
        }

        public IReadOnlyList<ElementSummary> ListElements(ElementCategoryDef category)
        {
            Touch("ListElements");
            if (category.Has("OST_Levels"))
            {
                return Levels.Select(l => new ElementSummary(l.Id, "Levels", l.Name) { Elevation = l.Elevation }).ToList();
            }

            return _elements.Where(e => Vs1IsListed(category, e)).Select(Summarize).ToList();
        }

        public IReadOnlyList<ElementSummary?> SummarizeElements(IReadOnlyList<long> ids)
        {
            Touch("SummarizeElements");
            return ids.Select(id => Find(id) is FakeElement e ? Summarize(e) : null).ToList();
        }

        private ElementSummary Summarize(FakeElement e)
        {
            var summary = new ElementSummary(e.Id, e.Category, e.Name)
            {
                LevelId = e.LevelId,
                LevelName = e.LevelId.HasValue ? Levels.FirstOrDefault(l => l.Id == e.LevelId.Value)?.Name : null,
                TopLevelId = e.TopLevelId,
                TopLevelName = e.TopLevelId.HasValue ? Levels.FirstOrDefault(l => l.Id == e.TopLevelId.Value)?.Name : null,
                Mark = e.Params.TryGetValue("Mark", out FakeParam? mark) ? mark.Display() : null,
                IsPinned = e.Pinned,
                Z = Lv1L1ZOf(e),
            };
            switch (Vs1OstOf(e))
            {
                case "OST_Walls":
                case "OST_Grids":
                    summary.Start = e.Start;
                    summary.End = e.End;
                    break;
                case "OST_Floors":
                    if (e.Boundary.Count > 0)
                    {
                        summary.Min = new XY(e.Boundary.Min(p => p.X), e.Boundary.Min(p => p.Y));
                        summary.Max = new XY(e.Boundary.Max(p => p.X), e.Boundary.Max(p => p.Y));
                    }

                    break;
                default:
                    summary.Point = e.Start;
                    break;
            }

            return summary;
        }

        private readonly Stack<UndoStep> _undo = new Stack<UndoStep>();

        /// <summary>
        /// Bước gộp GB: id Revit giả sẽ cấp cho phần tử tạo tiếp theo (id cấp tăng dần, không dùng lại). Để kịch bản Claude giả nhắc
        /// tới phần tử mà một lệnh trước đó trong cùng lượt sẽ tạo (vd đặt family lên tường kính vừa vẽ).
        /// </summary>
        public long NextElementId => _nextId;

        /// <summary>Số bước hoàn tác đang có (mỗi Transaction đã commit là một bước, như Ctrl+Z của Revit).</summary>
        public int UndoSteps => _undo.Count;

        /// <summary>Như bấm Ctrl+Z trong Revit: bỏ đúng Transaction commit gần nhất. Trả tên bước đã bỏ, hoặc null nếu không còn.</summary>
        public string? Undo()
        {
            if (_undo.Count == 0)
            {
                return null;
            }

            UndoStep step = _undo.Pop();
            _elements.Clear();
            _elements.AddRange(step.Elements);
            Levels.Clear();
            Levels.AddRange(step.Levels);
            GridNames.Clear();
            GridNames.AddRange(step.Grids);
            Types.Clear();
            Types.AddRange(step.Types); // bước gộp GB: loại của family nạp bằng load_family (M5) mất theo Ctrl+Z, như Revit
            _nextId = step.NextId;
            return step.Name;
        }

        /// <summary>Ảnh chụp mô hình (id, nhóm, tên, toạ độ, thông số) để so "trước / sau".</summary>
        /// <remarks>
        /// Bước test giai đoạn 7: thêm tầng, tầng trên, giá trị (chiều cao, cao độ), đường biên và cao độ tầng. Trước đây hoàn tác
        /// hay lệnh bị từ chối làm đổi chiều cao tường, biên sàn hay cao độ tầng thì ảnh chụp vẫn giống, test "mô hình không đổi"
        /// không thấy.
        /// </remarks>
        public string Fingerprint() => string.Join("\n", _elements.OrderBy(e => e.Id).Select(e =>
                e.Id + "|" + e.Category + "|" + e.Name + "|" + Exact(e.Start) + "|" + Exact(e.End) + "|" + e.HostId + "|" + e.LevelId + "|" + e.TopLevelId + "|"
                + e.TypeId + "|" + e.Value.ToString("R", CultureInfo.InvariantCulture) + "|" + e.Z.ToString("R", CultureInfo.InvariantCulture) + "|" + e.Pinned + "|"
                + string.Join(";", e.Boundary.Select(Exact)) + "|"
                + string.Join(",", e.Params.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + p.Value.Display()))
                + (e.Extra.Count == 0 ? string.Empty : "|" + string.Join(",", e.Extra.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + ExtraText(p.Value))))))
            + "\nlevels:" + string.Join(",", Levels.Select(l => l.Id + ":" + l.Name + "@" + l.Elevation.ToString("R", CultureInfo.InvariantCulture)))
            + "\ngrids:" + string.Join(",", GridNames);

        private static string ExtraText(object? value) => value is XY point ? Exact(point)
            : value is double number ? number.ToString("R", CultureInfo.InvariantCulture)
            : Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;

        private static string Exact(XY point) =>
            point.X.ToString("R", CultureInfo.InvariantCulture) + "," + point.Y.ToString("R", CultureInfo.InvariantCulture);

        private sealed class UndoStep
        {
            public UndoStep(string name, List<FakeElement> elements, List<LevelInfo> levels, List<string> grids, List<TypeInfo> types, long nextId)
            {
                Name = name;
                Elements = elements;
                Levels = levels;
                Grids = grids;
                Types = types;
                NextId = nextId;
            }

            public string Name { get; }

            public List<FakeElement> Elements { get; }

            public List<LevelInfo> Levels { get; }

            public List<string> Grids { get; }

            public List<TypeInfo> Types { get; }

            public long NextId { get; }
        }

        /// <summary>Giai đoạn 4: phần tử đang do người khác giữ (id → tên người giữ; chuỗi rỗng = Revit không cho biết tên).</summary>
        public Dictionary<long, string> OwnedByOthers { get; } = new Dictionary<long, string>();

        /// <summary>Giai đoạn 4: phần tử đã đổi trên file trung tâm (phải Reload Latest).</summary>
        public HashSet<long> ChangedInCentral { get; } = new HashSet<long>();

        /// <summary>Số lần lệnh hỏi quyền sửa phần tử (giai đoạn 4).</summary>
        public int OwnershipChecks { get; private set; }

        public string? ElementsProblem(IReadOnlyList<long> elementIds)
        {
            Touch("ElementsProblem");
            OwnershipChecks++;
            var problems = new List<string>();
            foreach (long id in elementIds.Distinct())
            {
                string? name = Find(id)?.Name;
                if (OwnedByOthers.TryGetValue(id, out string? owner))
                {
                    problems.Add(ToolErrors.OwnedBy(id, name, owner));
                }
                else if (ChangedInCentral.Contains(id))
                {
                    problems.Add(ToolErrors.ChangedInCentral(id, name));
                }
            }

            return problems.Count == 0 ? null : ToolErrors.ElementsNotEditable(problems, problems.Count);
        }

        /// <summary>Bước khép K1 (tên cũ <c>Nc1HostsOf</c> ở FakeRevit.Nc1.cs): tường / sàn / mái / trần chủ, như bản Revit thật.</summary>
        public IReadOnlyList<long> HostObjectsOf(IReadOnlyList<long> ids)
        {
            Touch("HostObjectsOf");
            var given = new HashSet<long>(ids);
            return ids.Select(Find)
                .Where(e => e != null && e.HostId.HasValue && !given.Contains(e.HostId.Value))
                .Select(e => Find(e!.HostId!.Value))
                .Where(h => h != null && (h.Category == "Walls" || h.Category == "Floors" || h.Category == "Roofs" || h.Category == "Ceilings"))
                .Select(h => h!.Id)
                .Distinct()
                .ToList();
        }

        /// <remarks>
        /// Đợt nâng cấp N0: <see cref="WriteScope.StairsEdit"/> giả như Revit thật sẽ làm sau đợt N2 (một bước hoàn tác tên
        /// "AIchatREVIT: &lt;lệnh&gt;", lỗi thì không còn gì), ghi cách mở vào <see cref="CommittedScopes"/>. Bản Revit thật của N0
        /// còn báo "chưa hỗ trợ" (<c>RevitTransactions.RunStairsScope</c>); đợt N2 điền phần thật.
        /// </remarks>
        public WriteOutcome<T> RunWrite<T>(string toolName, WriteScope scope, Func<IRevitWriter, T> work)
        {
            Touch("RunWrite");
            if (!Enum.IsDefined(typeof(WriteScope), scope))
            {
                throw new ArgumentOutOfRangeException(nameof(scope));
            }

            if (scope == WriteScope.Group || scope == WriteScope.GroupTemporary)
            {
                return RunGroup(toolName, scope, work);
            }

            if (_inTransaction || _exportScope != null)
            {
                throw new InvalidOperationException("Transaction lồng nhau");
            }

            if (scope == WriteScope.Export || scope == WriteScope.ExportTemporaryTransaction)
            {
                return RunExport(toolName, scope, work);
            }

            // Đợt LV1 (gộp bước): trong nhóm của run_steps, Transaction của từng bước mang tên bên trong (không tiền tố), như Revit thật.
            string name = _inGroup ? ToolNames.InnerTransactionName(toolName) : ToolNames.TransactionName(toolName);
            List<FakeElement> snapshot = _elements.Select(e => e.Clone()).ToList();
            List<LevelInfo> levels = Levels.ToList();
            List<string> grids = GridNames.ToList();
            List<TypeInfo> types = Types.ToList();
            long nextId = _nextId;
            _inTransaction = true;
            _writeOps = 0;
            try
            {
                T value = work(this);
                if (_inGroup)
                {
                    GroupInnerCommitted.Add(name);
                }
                else
                {
                    Committed.Add(name);
                    CommittedScopes.Add(scope);
                }

                _undo.Push(new UndoStep(name, snapshot, levels, grids, types, nextId));
                return new WriteOutcome<T>(value, WarningsToReport.ToList());
            }
            catch (Exception ex)
            {
                _elements.Clear();
                _elements.AddRange(snapshot);
                Levels.Clear();
                Levels.AddRange(levels);
                GridNames.Clear();
                GridNames.AddRange(grids);
                Types.Clear();
                Types.AddRange(types);
                _nextId = nextId;
                if (!_inGroup)
                {
                    RolledBack.Add(name);
                }

                if (ex is ToolException)
                {
                    throw;
                }

                throw new ToolException(ToolErrors.Unexpected(toolName, ex), ex);
            }
            finally
            {
                _inTransaction = false;
            }
        }

        public CreatedLevel CreateLevel(double elevation, string? name, bool createPlanView)
        {
            WriteOp();
            long id = _nextId++;
            string actual = name ?? "Level " + (Levels.Count + 1).ToString(CultureInfo.InvariantCulture);
            Levels.Add(new LevelInfo(id, actual, elevation));
            var level = new FakeElement { Id = id, Category = "Levels", Name = actual, Value = elevation };
            level.Params["Elevation"] = new FakeParam(ParameterKind.Length, false, elevation);
            Add(level);
            return new CreatedLevel { Id = id, Name = actual, Elevation = elevation, PlanViewName = createPlanView ? actual : null };
        }

        public CreatedGrid CreateGrid(XY start, XY end, string? name)
        {
            WriteOp();
            long id = _nextId++;
            string actual = name ?? "G" + (GridNames.Count + 1).ToString(CultureInfo.InvariantCulture);
            GridNames.Add(actual);
            Add(new FakeElement { Id = id, Category = "Grids", Name = actual, Start = start, End = end });
            return new CreatedGrid { Id = id, Name = actual, Length = start.DistanceTo(end) };
        }

        public CreatedWall CreateWall(WallRequest request)
        {
            WriteOp();
            LevelInfo level = Level(request.LevelId);
            TypeInfo type = Type(request.TypeId, TypeKind.Wall);
            double height = request.TopLevelId.HasValue ? Level(request.TopLevelId.Value).ProjectElevation + request.TopOffset - (level.ProjectElevation + request.BaseOffset) : request.Height;
            var wall = new FakeElement
            {
                Id = _nextId++,
                Category = "Walls",
                Name = type.FullName,
                LevelId = level.Id,
                TopLevelId = request.TopLevelId,
                Start = request.Start,
                End = request.End,
                Value = height,
            };
            wall.Params["Comments"] = new FakeParam(ParameterKind.Text, false, null);
            wall.Params["Unconnected Height"] = new FakeParam(ParameterKind.Length, request.TopLevelId.HasValue, height);
            wall.Params["Area"] = new FakeParam(ParameterKind.Area, true, 0.0);
            wall.Params["Room Bounding"] = new FakeParam(ParameterKind.YesNo, false, 1L);
            wall.Params["Structural"] = new FakeParam(ParameterKind.YesNo, false, request.Structural ? 1L : 0L);
            wall.Params["Base Offset"] = new FakeParam(ParameterKind.Length, false, request.BaseOffset);
            wall.Extra["lv1l1.baseOffset"] = request.BaseOffset;
            if (request.TopLevelId.HasValue)
            {
                wall.Extra["lv1l1.topOffset"] = request.TopOffset;
            }

            double length = request.Start.DistanceTo(request.End);
            if (request.ArcThrough.HasValue)
            {
                wall.Extra["lv1l1.arc"] = request.ArcThrough.Value;
                length = Lv1L1Geometry.ArcLength(request.Start, request.End, request.ArcThrough.Value);
            }

            if (request.LocationLine.HasValue)
            {
                wall.Extra["lv1l1.locationLine"] = (int)request.LocationLine.Value;
            }

            Add(wall);
            AddLv1RsExtraElements(wall);
            return new CreatedWall { Id = wall.Id, Length = length, Height = height, Thickness = type.Thickness };
        }

        public CreatedFloor CreateFloor(FloorRequest request)
        {
            WriteOp();
            Type(request.TypeId, TypeKind.Floor);
            var floor = new FakeElement { Id = _nextId++, Category = "Floors", Name = "Floor", LevelId = Level(request.LevelId).Id, Boundary = request.Boundary.ToList(), Value = request.Offset };
            if (request.Holes.Count > 0)
            {
                floor.Extra["lv1l1.holes"] = request.Holes.Count;
            }

            if (request.SlopeStart.HasValue)
            {
                floor.Extra["lv1l1.slopeTan"] = request.SlopeTan;
            }

            Add(floor);
            double area = Math.Abs(PlanGeometry.SignedArea(request.Boundary)) - request.Holes.Sum(h => Math.Abs(PlanGeometry.SignedArea(h.ToList())));
            return new CreatedFloor { Id = floor.Id, Area = area, Thickness = Mm(150), Slope = request.SlopeStart.HasValue ? request.SlopeTan : (double?)null };
        }

        public CreatedInstance PlaceColumn(ColumnRequest request)
        {
            WriteOp();
            TypeInfo type = Type(request.TypeId, TypeKind.Column);
            double height = Level(request.TopLevelId).ProjectElevation + request.TopOffset - (Level(request.BaseLevelId).ProjectElevation + request.BaseOffset);
            var column = new FakeElement { Id = _nextId++, Category = type.Category, Name = type.FullName, LevelId = request.BaseLevelId, TopLevelId = request.TopLevelId, Start = request.Point, Value = height };
            column.Params["Rotation"] = new FakeParam(ParameterKind.Angle, true, request.Rotation);
            column.Extra["lv1l1.baseOffset"] = request.BaseOffset;
            column.Extra["lv1l1.topOffset"] = request.TopOffset;
            Add(column);
            return new CreatedInstance { Id = column.Id, Location = request.Point, Height = height };
        }

        public CreatedInstance PlaceOpening(OpeningRequest request)
        {
            WriteOp();
            FakeElement wall = Find(request.WallId) ?? throw new ToolException("Element " + request.WallId + " does not exist in the model.");
            if (wall.Category != "Walls")
            {
                throw new ToolException("Element " + request.WallId + " is not a wall.");
            }

            double length = wall.Start.DistanceTo(wall.End);
            if (request.OffsetAlongWall > length)
            {
                throw new ToolException("offset is beyond the end of the wall.");
            }

            TypeInfo type = Types.First(t => t.Id == request.TypeId);
            double t = request.OffsetAlongWall / length;
            var point = new XY(wall.Start.X + ((wall.End.X - wall.Start.X) * t), wall.Start.Y + ((wall.End.Y - wall.Start.Y) * t));
            double sill = request.SillHeight ?? Mm(type.Kind == TypeKind.Window ? 900 : 0);
            var opening = new FakeElement { Id = _nextId++, Category = type.Category, Name = type.FullName, LevelId = wall.LevelId, HostId = wall.Id, Start = point, Value = sill };
            Add(opening);
            Lv1L2Orient(opening, wall, request, out XY facing, out XY hand);
            return new CreatedInstance { Id = opening.Id, Location = point, SillHeight = sill, HostName = "wall " + wall.Id, Facing = facing, Hand = hand };
        }

        public CreatedInstance PlaceInstance(InstanceRequest request)
        {
            WriteOp();
            TypeInfo type = Type(request.TypeId, TypeKind.Family);
            var instance = new FakeElement { Id = _nextId++, Category = type.Category, Name = type.FullName, LevelId = request.LevelId, Start = request.Point, Value = request.Offset };
            instance.Params["Rotation"] = new FakeParam(ParameterKind.Angle, true, request.Rotation);
            Add(instance);
            return new CreatedInstance { Id = instance.Id, Location = request.Point };
        }

        public string SetParameter(long elementId, string parameterName, ParameterSetting value)
        {
            WriteOp();
            AddLv1RsEditExtras();
            FakeParam param = Find(elementId)!.Params[parameterName];
            if (param.ReadOnly)
            {
                throw new ToolException("read-only");
            }

            param.Value = value.Number ?? (object?)value.Integer ?? value.Text;
            return param.Display() ?? string.Empty;
        }

        public int Delete(IReadOnlyList<long> ids)
        {
            WriteOp();
            HashSet<long> doomed = Dependents(new HashSet<long>(ids));
            Levels.RemoveAll(l => doomed.Contains(l.Id));
            int removed = _elements.RemoveAll(e => doomed.Contains(e.Id));
            return removed;
        }

        public void Move(IReadOnlyList<long> ids, Vector3 offset)
        {
            WriteOp();
            var moving = new HashSet<long>(ids);
            foreach (FakeElement element in _elements.Where(e => moving.Contains(e.Id) || (e.HostId.HasValue && moving.Contains(e.HostId.Value))).ToList())
            {
                if (element.Pinned)
                {
                    throw new ToolException("Revit giả: phần tử " + element.Id + " bị ghim.");
                }

                Shift(element, offset);
            }
        }

        public IReadOnlyList<IReadOnlyList<long>> Copy(IReadOnlyList<long> ids, Vector3 step, int copies, long? targetLevelId)
        {
            WriteOp();
            var roots = new HashSet<long>(ids);
            List<FakeElement> sources = _elements.Where(e => roots.Contains(e.Id)).ToList();
            List<FakeElement> hosted = _elements.Where(e => e.HostId.HasValue && roots.Contains(e.HostId.Value) && !roots.Contains(e.Id)).ToList();
            var result = new List<IReadOnlyList<long>>();
            for (int k = 1; k <= copies; k++)
            {
                var map = new Dictionary<long, long>();
                var created = new List<long>();
                foreach (FakeElement source in sources.Concat(hosted))
                {
                    FakeElement copy = source.Clone();
                    copy.Id = _nextId++;
                    copy.Pinned = false;
                    map[source.Id] = copy.Id;
                    Shift(copy, step.Times(k));
                    if (targetLevelId.HasValue && !source.HostId.HasValue)
                    {
                        LevelInfo target = Level(targetLevelId.Value);
                        LevelInfo baseLevel = Level(source.LevelId ?? throw new ToolException("Revit giả: phần tử " + source.Id + " không có tầng."));
                        double rise = target.Elevation - baseLevel.Elevation;
                        copy.LevelId = target.Id;
                        if (source.TopLevelId.HasValue)
                        {
                            double topElevation = Level(source.TopLevelId.Value).Elevation + rise;
                            LevelInfo? newTop = Levels.FirstOrDefault(l => Math.Abs(l.Elevation - topElevation) < Mm(1));
                            copy.TopLevelId = newTop?.Id; // không có tầng tương ứng: chiều cao cố định, giữ nguyên
                        }
                    }

                    _elements.Add(copy);
                    created.Add(copy.Id);
                }

                foreach (long id in created)
                {
                    FakeElement copy = Find(id)!;
                    if (copy.HostId.HasValue && map.TryGetValue(copy.HostId.Value, out long newHost))
                    {
                        copy.HostId = newHost;
                        copy.LevelId = Find(newHost)!.LevelId;
                    }
                }

                result.Add(created);
            }

            return result;
        }

        private static void Shift(FakeElement element, Vector3 offset)
        {
            element.Start = new XY(element.Start.X + offset.X, element.Start.Y + offset.Y);
            element.End = new XY(element.End.X + offset.X, element.End.Y + offset.Y);
            element.Boundary = element.Boundary.Select(p => new XY(p.X + offset.X, p.Y + offset.Y)).ToList();
            element.Z += offset.Z;
        }

        /// <summary>Như Revit: xoá một phần tử thì xoá theo phần tử nó chứa (cửa trên tường), phần tử trên tầng bị xoá, phần tử của loại bị xoá.</summary>
        private HashSet<long> Dependents(HashSet<long> roots)
        {
            var doomed = new HashSet<long>(roots);
            bool grew = true;
            while (grew)
            {
                grew = false;
                foreach (FakeElement element in _elements)
                {
                    if (doomed.Contains(element.Id))
                    {
                        continue;
                    }

                    if ((element.HostId.HasValue && doomed.Contains(element.HostId.Value))
                        || (element.LevelId.HasValue && doomed.Contains(element.LevelId.Value))
                        || (element.TypeId.HasValue && doomed.Contains(element.TypeId.Value)))
                    {
                        doomed.Add(element.Id);
                        grew = true;
                    }
                }
            }

            return doomed;
        }

        /// <summary>Thêm một loại (type) như phần tử của mô hình, kèm một thông số loại.</summary>
        public FakeElement AddTypeElement(string category, string name)
        {
            var type = new FakeElement { Id = _nextId++, Category = category, Name = name, IsType = true };
            type.Params["Comments"] = new FakeParam(ParameterKind.Text, false, null);
            type.Params["Width"] = new FakeParam(ParameterKind.Length, false, Mm(200));
            Add(type);
            return type;
        }

        public FakeElement AddWall(XY startMm, XY endMm)
        {
            var wall = new FakeElement
            {
                Id = _nextId++,
                Category = "Walls",
                Name = "Basic Wall: Generic - 200mm",
                LevelId = 1,
                Start = new XY(Mm(startMm.X), Mm(startMm.Y)),
                End = new XY(Mm(endMm.X), Mm(endMm.Y)),
            };
            wall.Params["Comments"] = new FakeParam(ParameterKind.Text, false, null);
            wall.Params["Unconnected Height"] = new FakeParam(ParameterKind.Length, false, Mm(3000));
            Add(wall);
            return wall;
        }

        public FakeElement? Find(long id) => _elements.FirstOrDefault(e => e.Id == id);

        private void Add(FakeElement element) => _elements.Add(element);

        private ElementInfo Describe(FakeElement element) => new ElementInfo(element.Id, element.Category, element.Name)
        {
            LevelName = element.LevelId.HasValue ? Levels.FirstOrDefault(l => l.Id == element.LevelId.Value)?.Name : null,
            IsType = element.IsType,
            IsLevel = element.Category == "Levels",
        };

        private LevelInfo Level(long id) => Levels.FirstOrDefault(l => l.Id == id) ?? throw new InvalidOperationException("Không có tầng " + id);

        private TypeInfo Type(long id, TypeKind kind)
        {
            TypeInfo type = Types.FirstOrDefault(t => t.Id == id) ?? throw new InvalidOperationException("Không có loại " + id);
            if (type.Kind != kind)
            {
                throw new InvalidOperationException("Sai loại " + id);
            }

            return type;
        }

        /// <summary>
        /// Đợt nâng cấp 2 (M0): như Revit thật cho lệnh xuất. <see cref="WriteScope.Export"/>: chạy việc KHÔNG có Transaction;
        /// <see cref="WriteScope.ExportTemporaryTransaction"/>: có Transaction (tạm) rồi luôn huỷ. Cả hai: thao tác ghi mô hình
        /// (<see cref="WriteOp"/>) ném lỗi; thao tác xuất giả gọi <see cref="ExportOp"/>. Xong thì ghi tên lệnh vào
        /// <see cref="Committed"/> và cách mở vào <see cref="CommittedScopes"/> (lệnh đã chạy xong) nhưng KHÔNG thêm bước hoàn tác
        /// (<see cref="UndoSteps"/> không đổi) và mô hình trả về đúng như trước; lỗi thì ghi <see cref="RolledBack"/> như lệnh ghi.
        /// </summary>
        private WriteOutcome<T> RunExport<T>(string toolName, WriteScope scope, Func<IRevitWriter, T> work)
        {
            string name = ToolNames.TransactionName(toolName);
            List<FakeElement> snapshot = _elements.Select(e => e.Clone()).ToList();
            List<LevelInfo> levels = Levels.ToList();
            List<string> grids = GridNames.ToList();
            long nextId = _nextId;
            string before = Fingerprint();
            _exportScope = scope;
            _inTransaction = scope == WriteScope.ExportTemporaryTransaction;
            _writeOps = 0;
            try
            {
                T value = work(this);
                if (Fingerprint() != before)
                {
                    throw new InvalidOperationException("Lệnh xuất đã đổi mô hình");
                }

                Committed.Add(name);
                CommittedScopes.Add(scope);
                return new WriteOutcome<T>(value, WarningsToReport.ToList());
            }
            catch (Exception ex)
            {
                RolledBack.Add(name);
                if (ex is ToolException)
                {
                    throw;
                }

                throw new ToolException(ToolErrors.Unexpected(toolName, ex), ex);
            }
            finally
            {
                // Transaction tạm luôn huỷ; lệnh xuất không đổi mô hình: trả lại đúng trạng thái trước.
                _elements.Clear();
                _elements.AddRange(snapshot);
                Levels.Clear();
                Levels.AddRange(levels);
                GridNames.Clear();
                GridNames.AddRange(grids);
                _nextId = nextId;
                _exportScope = null;
                _inTransaction = false;
            }
        }

        /// <summary>
        /// Đợt nâng cấp 2 (M0): thư mục gốc của thư mục xuất (như Documents của Revit thật): một thư mục tạm riêng cho mỗi Revit
        /// giả, chỉ tạo khi có lệnh xuất ghi file. Test đặt lại được; test dùng xong thì xoá (<see cref="DeleteExportBaseFolder"/>).
        /// </summary>
        public string ExportBaseFolder
        {
            get => _exportBaseFolder ?? (_exportBaseFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "AIchatREVIT-tests", "documents-" + Guid.NewGuid().ToString("N")));
            set => _exportBaseFolder = value;
        }

        /// <summary>
        /// Đợt nâng cấp 2 (M0): xoá thư mục xuất tạm của Revit giả (nếu đã tạo). Lối tắt bên trong chỉ bị gỡ, không đi vào
        /// đích. Không ném lỗi: hàm chạy trong Dispose của test, ném ở đó sẽ che mất câu Assert đang báo.
        /// </summary>
        public void DeleteExportBaseFolder()
        {
            if (_exportBaseFolder == null)
            {
                return;
            }

            try
            {
                M0.M0TempFolder.DeleteTree(_exportBaseFolder);
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                // Thư mục tạm: không xoá được thì thôi.
            }
        }

        /// <summary>File các thao tác xuất giả đã ghi (đường dẫn đầy đủ), theo thứ tự.</summary>
        public List<string> ExportedFiles { get; } = new List<string>();

        /// <summary>
        /// Đợt nâng cấp 2 (M0): thao tác xuất giả gọi đầu tiên (như <see cref="WriteOp"/> của thao tác ghi). Kiểm đang trong lệnh
        /// xuất đúng cách mở <paramref name="expected"/> (IFC: <see cref="WriteScope.ExportTemporaryTransaction"/>, còn lại:
        /// <see cref="WriteScope.Export"/>), giả lỗi giữa chừng theo <see cref="FailAtWrite"/>, rồi ghi một file giả nhỏ vào
        /// <paramref name="path"/> (thư mục phải có sẵn, như Revit: "The folder must exist"). Trả đường dẫn đã ghi.
        /// </summary>
        private string ExportOp(WriteScope expected, string path)
        {
            Touch("export");
            if (_exportScope != expected)
            {
                throw new InvalidOperationException("Xuất ngoài lệnh xuất (" + (_exportScope?.ToString() ?? "không có") + ", cần " + expected + ")");
            }

            _writeOps++;
            if (FailAtWrite.HasValue && _writeOps == FailAtWrite.Value)
            {
                throw new ToolException("Revit giả xuất hỏng ở file thứ " + _writeOps + ".");
            }

            string? folder = System.IO.Path.GetDirectoryName(path);
            if (folder == null || !System.IO.Directory.Exists(folder))
            {
                throw new InvalidOperationException("Thư mục xuất chưa có: " + folder);
            }

            BeforeRevitTouchesFile?.Invoke(); // Revit thật mất một lúc giữa khi nhận đường dẫn và khi mở file
            System.IO.File.WriteAllText(path, "AIchatREVIT fake export " + expected);
            ExportedFiles.Add(path);
            return path;
        }

        /// <summary>Chen vào ngay trước khi Revit giả mở / ghi file theo đường dẫn (test tráo file: Revit thật không mở tức thì).</summary>
        public Action? BeforeRevitTouchesFile { get; set; }

        private void WriteOp()
        {
            Touch("write");
            if (_exportScope != null)
            {
                throw new InvalidOperationException("Ghi mô hình trong lệnh xuất");
            }

            if (!_inTransaction)
            {
                throw new InvalidOperationException("Ghi ngoài Transaction");
            }

            _writeOps++;
            if (FailAtWrite.HasValue && _writeOps == FailAtWrite.Value)
            {
                if (UnexpectedError != null)
                {
                    RevitNativeThrows(UnexpectedError);
                }

                if (FailWithUnexpected)
                {
                    throw new InvalidOperationException("Revit giả hỏng giữa chừng");
                }

                throw new ToolException("Revit giả từ chối phần tử thứ " + _writeOps + ".");
            }
        }

        private void Touch(string call)
        {
            Reads++;
            if (UnexpectedReadError != null && call == UnexpectedReadCall)
            {
                RevitNativeThrows(UnexpectedReadError);
            }

            if (MainThread != null && Thread.CurrentThread != MainThread)
            {
                lock (WrongThreadCalls)
                {
                    WrongThreadCalls.Add(call);
                }
            }
        }
    }
}
