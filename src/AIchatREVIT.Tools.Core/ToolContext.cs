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

        private readonly ToolSpec? _spec;

        private ExportLocations? _exports;

        public ToolContext(IRevitBackend backend, ISafetyGate gate)
            : this(backend, gate, null)
        {
        }

        /// <param name="spec">
        /// Lệnh đang chạy (ToolService luôn truyền): <see cref="Write{T}"/> chỉ nhận lệnh khai báo là lệnh ghi, đúng tên lệnh, và
        /// lệnh khai báo là lệnh phá thì ý định ghi cũng phải là lệnh phá (để luôn hỏi). Lưới an toàn của bước test giai đoạn 4:
        /// lệnh thêm sau khai báo sai cờ thì lỗi rõ, không lặng lẽ bỏ qua luật chỉ đọc hay câu hỏi xoá.
        /// </param>
        internal ToolContext(IRevitBackend backend, ISafetyGate gate, ToolSpec? spec)
        {
            Backend = backend ?? throw new ArgumentNullException(nameof(backend));
            Gate = gate ?? throw new ArgumentNullException(nameof(gate));
            _spec = spec;
        }

        public IRevitBackend Backend { get; }

        /// <summary>Danh mục loại phần tử (đợt vẽ shop A1). Test thay bằng danh mục có thêm loại giả.</summary>
        public ElementCatalog Catalog { get; internal set; } = ElementCatalog.Default;

        /// <summary>Thẻ hỏi khi khách đổi file sau khi gửi tin; null = không hỏi (ngữ cảnh một bước của <c>run_steps</c>: cả nhóm hỏi một lần).</summary>
        internal FileSwitchGate? FileSwitch { get; set; }

        /// <summary>Lượt chat đang chạy lúc lệnh tới (<see cref="FileSwitchGate.CurrentTurn"/>).</summary>
        internal object? ArrivalTurn { get; set; }

        /// <summary>
        /// Hỏi "ghi vào file này?" nếu cần, trước mọi thay đổi (kể cả lượt chạy thử). Đang xem trước thì không hỏi: cổng xem trước chặn.
        /// </summary>
        internal void ConfirmSwitchedFile()
        {
            if (FileSwitch != null && !(Gate is PreviewGate preview && preview.IsPreviewing))
            {
                FileSwitch.Check(Backend, ArrivalTurn);
            }
        }

        /// <summary>Vẽ shop A7: nơi chọn và phóng tới phần tử cho khách xem (<c>check_3d show</c>); add-in gắn, không có thì null.</summary>
        public IElementViewer? ElementViewer { get; internal set; }

        /// <summary>Mã file khách đang xem lúc lệnh tới (null khi không biết); lệnh đọc đụng tới phần chọn của khách kiểm theo mã này.</summary>
        internal string? ArrivalDocumentKey { get; set; }

        /// <summary>
        /// Đợt UX nhóm D: nơi lệnh báo tiến độ và nhận yêu cầu huỷ của người dùng (ToolService gắn khi chạy lệnh trên luồng chính;
        /// chạy ngoài ToolService thì không báo, không huỷ).
        /// </summary>
        public IToolProgress Progress { get; internal set; } = NoToolProgress.Instance;

        /// <summary>
        /// Làm từng phần tử của lệnh ghi hàng loạt, báo tiến độ và kiểm cờ huỷ TRƯỚC mỗi phần tử (điểm an toàn: chưa làm dở phần tử
        /// nào). Người dùng đã bấm Dừng thì ném <see cref="ToolCancelledException"/>: gọi trong <see cref="Write{T}"/> thì Transaction
        /// của lệnh được rollback nguyên, mô hình về như trước lệnh. Không thêm đường nào qua cổng an toàn: chỉ dùng bên trong
        /// <see cref="Write{T}"/>.
        /// </summary>
        public List<TResult> Steps<TItem, TResult>(IEnumerable<TItem> items, Func<TItem, TResult> step)
        {
            return Steps(items, (item, index) => step(item));
        }

        /// <inheritdoc cref="Steps{TItem,TResult}(IEnumerable{TItem},Func{TItem,TResult})"/>
        public List<TResult> Steps<TItem, TResult>(IEnumerable<TItem> items, Func<TItem, int, TResult> step)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items));
            }

            if (step == null)
            {
                throw new ArgumentNullException(nameof(step));
            }

            List<TItem> list = items as List<TItem> ?? items.ToList();
            var results = new List<TResult>(list.Count);
            Progress.Begin(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                Progress.Checkpoint(i);
                results.Add(step(list[i], i));
            }

            return results;
        }

        public ISafetyGate Gate { get; }

        public IUnitConverter Units => Backend.Units;

        /// <summary>
        /// Đợt nâng cấp 2 (M0): nơi lệnh xuất ghi file (<c>Documents\AIchatREVIT\Xuat\…</c>; trong test là thư mục tạm của Revit giả).
        /// Lệnh xuất không bao giờ nhận đường dẫn từ Claude: thư mục, tên file đều qua đây.
        /// </summary>
        public ExportLocations Exports => _exports ?? (_exports = new ExportLocations(Backend.ExportBaseFolder));

        public IReadOnlyList<LevelInfo> Levels => _levels ?? (_levels = Backend.GetLevels().OrderBy(l => l.ProjectElevation).ToList());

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

            // Mỗi lệnh ghi đúng một Transaction (một bước Ctrl+Z): lần ghi thứ hai trong cùng lệnh là lỗi của lệnh.
            if (LastIntent != null)
            {
                throw new InvalidOperationException("A command may write only once (one undo step).");
            }

            if (_spec != null)
            {
                if (!_spec.Writes || !string.Equals(intent.ToolName, _spec.Name, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("Command " + _spec.Name + " is not declared as a write command named " + intent.ToolName + ".");
                }

                if (_spec.Destructive && !intent.Destructive)
                {
                    throw new InvalidOperationException("Command " + _spec.Name + " is destructive; its write must be marked destructive so the user is asked.");
                }
            }

            LastIntent = intent;
            // Khách đang xem file khác thì không hỏi, không ghi. Kiểm lại lần nữa sau cổng an toàn: thẻ xác nhận có thể mở lâu.
            DocumentGuard.Check(Backend);
            if (intent.ElementIds.Count > 0)
            {
                string? problem = Backend.ElementsProblem(intent.ElementIds);
                if (problem != null)
                {
                    throw new SafetyRefusalException(problem, declinedByUser: false);
                }
            }

            ConfirmSwitchedFile();
            SafetyDecision decision = Gate.Review(intent);
            if (!decision.Allowed)
            {
                throw new SafetyRefusalException(decision.Reason ?? ToolErrors.WriteRefused, decision.DeclinedByUser);
            }

            DocumentGuard.Check(Backend);
            if (intent.Plan == null)
            {
                WriteOutcome<T> plain = Backend.RunWrite(intent.ToolName, intent.Scope, work);
                LastWriteWarnings = plain.Warnings;
                return plain;
            }

            // Đợt LV1: lệnh có kế hoạch tạo mới đã được khách đồng ý theo ĐÚNG danh sách đó. Lấy tập id phần tử mô hình trước và sau khi làm,
            // bên trong Transaction (hoặc nhóm Transaction của run_steps): số phần tử MỚI (id có sau mà trước không có) nhiều hơn kế hoạch
            // thì ném lỗi, cả lệnh bị hoàn tác. Đếm theo id (bước LV1-RS), không theo hiệu số: lệnh vừa xoá vừa tạo không lấy phần xoá bù
            // cho phần tạo thừa. Bộ liệt kê không có (null) thì lệnh chạy theo kế hoạch đã khai (Revit giả của test luôn liệt kê được).
            int declared = intent.Plan.Total;
            WriteOutcome<T> planned = Backend.RunWrite(intent.ToolName, intent.Scope, writer =>
            {
                IReadOnlyCollection<long>? before = Backend.ModelElementIds();
                T result = work(writer);
                IReadOnlyCollection<long>? after = Backend.ModelElementIds();
                int? created = NewElementCount(before, after);
                if (created.HasValue && created.Value > (long)declared + SafetyLimits.PlanOvershootAllowed)
                {
                    throw new ToolException(ToolErrors.PlanExceeded(declared, created.Value)) { Diagnostic = NewElementKinds(before!, after!) };
                }

                return result;
            });
            LastWriteWarnings = planned.Warnings;
            return planned;
        }

        /// <summary>
        /// Vẽ shop B1: dữ liệu shop của dự án đang mở; null khi file chưa thuộc dự án nào. Chỉ hỏi (đọc đĩa) khi một lệnh thật sự cần, một lần
        /// mỗi lệnh.
        /// </summary>
        public IShopBook? ShopBook => _shopBook ?? (_shopBook = ShopBookSource?.Invoke());

        internal Func<IShopBook?>? ShopBookSource { get; set; }

        private IShopBook? _shopBook;

        /// <summary>
        /// Đường ghi DỮ LIỆU DỰ ÁN (không đổi mô hình): cùng cổng an toàn và xem trước như mọi lệnh ghi (cổng luôn hỏi), nhưng không mở
        /// Transaction. <paramref name="intent"/> phải dựng bằng <see cref="WriteIntent.ForProjectData"/>.
        /// </summary>
        public T SaveProjectData<T>(WriteIntent intent, Func<T> save)
        {
            if (intent == null)
            {
                throw new ArgumentNullException(nameof(intent));
            }

            if (LastIntent != null)
            {
                throw new InvalidOperationException("A command may write only once.");
            }

            if (!intent.IsProjectData || (_spec != null && (!_spec.Writes || _spec.Destructive || !string.Equals(intent.ToolName, _spec.Name, StringComparison.Ordinal))))
            {
                throw new InvalidOperationException("Command " + intent.ToolName + " may not save project data this way.");
            }

            LastIntent = intent;
            DocumentGuard.Check(Backend);
            ConfirmSwitchedFile();
            SafetyDecision decision = Gate.Review(intent);
            if (!decision.Allowed)
            {
                throw new SafetyRefusalException(decision.Reason ?? ToolErrors.WriteRefused, decision.DeclinedByUser);
            }

            DocumentGuard.Check(Backend); // thẻ có thể mở lâu: khách đổi file thì không ghi
            // …và trong lúc thẻ mở, dự án có thể bị gỡ hay file được gắn sang dự án khác: thẻ nói về dự án cũ nên không ghi.
            if (_shopBook != null && ShopBookSource != null && !string.Equals(ShopBookSource()?.Key, _shopBook.Key, StringComparison.Ordinal))
            {
                throw new SafetyRefusalException(ShopErrors.ProjectChanged, declinedByUser: false);
            }

            return save();
        }

        /// <summary>
        /// Cảnh báo Revit (đầy đủ, chưa cắt) của lần ghi vừa xong của ngữ cảnh này; rỗng nếu chưa ghi. Đợt LV1 (gộp bước): <c>run_steps</c> gom cảnh báo
        /// của mọi bước thành một danh sách có trần cho cả lệnh.
        /// </summary>
        internal IReadOnlyList<string> LastWriteWarnings { get; private set; } = new string[0];

        /// <summary>Nhóm của các phần tử mới kèm số đếm ("plan_exceeded Walls=4 Floors=1"), cho nhật ký chẩn đoán: biết ngay thứ gì bị đếm thừa.</summary>
        private string NewElementKinds(IReadOnlyCollection<long> before, IReadOnlyCollection<long> after)
        {
            try
            {
                var known = new HashSet<long>(before);
                List<long> added = after.Where(id => !known.Contains(id)).Take(ToolLimits.MaxListElements).ToList();
                return "plan_exceeded " + string.Join(" ", Backend.DescribeElements(added).Where(e => e != null)
                    .GroupBy(e => e!.Category, StringComparer.Ordinal).Select(g => g.Key + "=" + Text(g.Count())));
            }
            catch (Exception)
            {
                return "plan_exceeded";
            }
        }

        /// <summary>
        /// Số phần tử MỚI giữa hai lần liệt kê id (có ở <paramref name="after"/> mà không có ở <paramref name="before"/>); null nếu một trong hai
        /// lần không liệt kê được. Phần tử bị xoá không được trừ vào.
        /// </summary>
        internal static int? NewElementCount(IReadOnlyCollection<long>? before, IReadOnlyCollection<long>? after)
        {
            if (before == null || after == null)
            {
                return null;
            }

            var known = new HashSet<long>(before);
            int created = 0;
            foreach (long id in after)
            {
                if (!known.Contains(id))
                {
                    created++;
                }
            }

            return created;
        }

        /// <summary>
        /// Đợt LV1 (gộp bước): chạy <paramref name="work"/> trong nhóm Transaction tạm của <c>run_steps</c> (<see cref="WriteScope.GroupTemporary"/>):
        /// luôn hoàn tác, mô hình không đổi, không có bước Ctrl+Z. Chỉ <c>run_steps</c> được gọi; việc bên trong là các lệnh TẠO MỚI đi qua cổng
        /// của lượt chạy thử (<c>RunStepsGate</c>: chỉ ghi lại, không cho xoá hay sửa phần tử có sẵn).
        /// </summary>
        internal T RunGroupTemporary<T>(Func<T> work)
        {
            if (_spec == null || !_spec.Writes || !string.Equals(_spec.Name, RunStepsTools.RunSteps, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Only run_steps may run its steps in a temporary group.");
            }

            return Backend.RunWrite(_spec.Name, WriteScope.GroupTemporary, writer => work()).Value;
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

        /// <summary>Tầng ngay trên <paramref name="level"/> (cao độ hình học <c>ProjectElevation</c> lớn hơn), hoặc null.</summary>
        public LevelInfo? LevelAbove(LevelInfo level) =>
            Levels.Where(l => l.ProjectElevation > level.ProjectElevation + Units.Mm(ToolLimits.PointToleranceMm)).OrderBy(l => l.ProjectElevation).FirstOrDefault();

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
                case TypeKind.Beam: return "beam type";
                case TypeKind.Roof: return "roof type";
                case TypeKind.Stairs: return "stairs type";
                case TypeKind.TitleBlock: return "title block";
                case TypeKind.FloorPlanView: return "floor plan view type";
                case TypeKind.SectionView: return "section view type";
                case TypeKind.View3D: return "3D view type";
                case TypeKind.Dimension: return "dimension type";
                case TypeKind.Tag: return "tag type";
                case TypeKind.CurtainWall: return "curtain wall type";
                case TypeKind.Mullion: return "mullion type";
                case TypeKind.Ceiling: return "ceiling type";
                case TypeKind.Railing: return "railing type";
                case TypeKind.Material: return "material";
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
