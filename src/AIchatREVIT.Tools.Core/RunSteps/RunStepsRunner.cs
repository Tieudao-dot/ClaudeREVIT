using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>Một bước đã đọc xong khỏi tham số của <c>run_steps</c> (đã kiểm cấu trúc, chưa chạy).</summary>
    internal sealed class StepDef
    {
        public StepDef(int index, ToolSpec spec, StepRule rule, string name, string? label, JsonValue args, IReadOnlyList<StepReference> references)
        {
            Index = index;
            Spec = spec;
            Rule = rule;
            Name = name;
            Label = label;
            Args = args;
            References = references;
        }

        /// <summary>Số thứ tự từ 1 (số báo trong câu lỗi).</summary>
        public int Index { get; }

        public ToolSpec Spec { get; }

        public StepRule Rule { get; }

        public string Name { get; }

        /// <summary>Nhãn do Claude đặt (một dòng), hoặc null.</summary>
        public string? Label { get; }

        public JsonValue Args { get; }

        public IReadOnlyList<StepReference> References { get; }

        /// <summary>Nhãn hiện ở tiến độ và thẻ: nhãn do Claude đặt, không có thì tên tiếng Việt của lệnh.</summary>
        public string Display => Label ?? Spec.Title;
    }

    /// <summary>Kết quả một bước đã chạy thật, để dựng câu trả lời.</summary>
    internal sealed class StepRun
    {
        public StepRun(StepDef step, JsonValue result, IReadOnlyList<long> ids, IReadOnlyList<string> warnings)
        {
            Step = step;
            Result = result;
            Ids = ids;
            Warnings = warnings;
        }

        /// <summary>Cảnh báo Revit của bước (đầy đủ).</summary>
        public IReadOnlyList<string> Warnings { get; }

        public StepDef Step { get; }

        public JsonValue Result { get; }

        public IReadOnlyList<long> Ids { get; }
    }

    /// <summary>
    /// Chạy một <c>run_steps</c> (đợt LV1, gộp bước, mục 4.2 và 4.4 của <c>docs/cai-thien/ke-hoach-lenh-ve.md</c>), trên luồng chính của Revit:
    /// <list type="number">
    /// <item><b>Xem trước</b> (chế độ Xem trước của khung chat đang bật): không chạy gì, mỗi bước một dòng "Sẽ làm"; cổng Xem trước từ chối.</item>
    /// <item><b>Chạy thử</b>: chỉ các bước TẠO MỚI, trong một nhóm Transaction tạm LUÔN hoàn tác (<see cref="WriteScope.GroupTemporary"/>), để đếm số
    /// phần tử thật mỗi bước tạo. Lỗi ở đây (tham số sai, Revit từ chối) báo ngay, trước khi hỏi khách điều gì.</item>
    /// <item><b>Duyệt</b>: phần tạo mới của cả nhóm gộp thành MỘT <see cref="CreationPlan"/> qua <see cref="ToolContext.Write{T}"/> (một thẻ danh
    /// sách, trần cứng, đối chiếu sau chạy: số phần tử MỚI theo id không được hơn kế hoạch).</item>
    /// <item><b>Chạy thật</b> trong MỘT <c>TransactionGroup</c> rồi <c>Assimilate</c> (<see cref="WriteScope.Group"/>): một bước Ctrl+Z. Bước nào lỗi,
    /// khách bấm Không, hay khách bấm Dừng thì <c>RollBack</c> cả nhóm. Mỗi bước vẫn tự đi qua <see cref="ToolContext.Write{T}"/>, qua
    /// <see cref="RunStepsGate"/> (xoá / sửa cái có sẵn vẫn hỏi khách như gọi riêng).</item>
    /// </list>
    /// </summary>
    internal sealed class RunStepsRunner
    {
        private readonly ToolContext _context;
        private readonly IReadOnlyList<StepDef> _steps;

        public RunStepsRunner(ToolContext context, IReadOnlyList<StepDef> steps)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _steps = steps ?? throw new ArgumentNullException(nameof(steps));
        }

        public JsonValue Run()
        {
            IToolProgressDetail? progress = _context.Progress as IToolProgressDetail;
            progress?.CountUnit("steps");

            WriteIntent intent;
            Func<IRevitWriter, List<StepRun>> work;
            DryRunResult? dry = null;
            if (_context.Gate is PreviewGate preview && preview.IsPreviewing)
            {
                // Xem trước: không chạy gì, mỗi bước một dòng "Sẽ làm". Cổng Xem trước từ chối ý định này (và ghi lại các dòng); còn lọt qua
                // là chế độ xem trước vừa tắt giữa chừng: không chạy gì cả.
                intent = PreviewIntent();
                work = writer => throw new ToolException(RunStepsErrors.PreviewChanged);
            }
            else
            {
                // Khách đổi file sau khi gửi tin: hỏi một lần cho cả nhóm, trước cả lượt chạy thử.
                _context.ConfirmSwitchedFile();
                RefuseLockedDeletes();

                // 1. Chạy thử: chỉ bước tạo mới, luôn hoàn tác; đếm phần tử thật.
                RunStepsGate planningGate = RunStepsGate.Recording(_context.Gate);
                dry = _context.RunGroupTemporary(() => DryRun(planningGate));

                // 2. Kế hoạch của cả nhóm và ý định ghi cho cổng an toàn (một thẻ cho cả phần tạo mới).
                int newElements = dry.Plan?.Total ?? 0;
                string summary = "Chạy " + Num(_steps.Count) + " bước liền một lượt (cả lượt là một bước Ctrl+Z)"
                    + (newElements > 0 ? ", tạo mới " + Num(newElements) + " phần tử." : ".");
                List<string> details = StepLines(dry);
                intent = dry.Plan != null
                    ? WriteIntent.ForCreationPlan(RunStepsTools.RunSteps, dry.Plan, 0, false, summary, details, null, WriteScope.Group)
                    : new WriteIntent(RunStepsTools.RunSteps, 0, false, summary, details, null, WriteScope.Group);

                // 3. Chạy thật trong một nhóm Transaction. Bước tạo mới trừ vào kế hoạch đã duyệt; bước xoá / sửa hỏi như khi gọi riêng.
                RunStepsGate runningGate = RunStepsGate.Running(_context.Gate, newElements);
                work = writer => RunForReal(runningGate);
            }

            WriteOutcome<List<StepRun>> outcome = _context.Write(intent, work);
            return BuildResult(outcome, dry?.Plan);
        }

        /// <summary>
        /// S8: bước xoá phần tử đã có (id ghi thẳng) mà Revit không cho xoá thì báo trước mọi thẻ, chưa làm gì. Id sai hay trùng thì để chính
        /// bước đó tự báo khi chạy.
        /// </summary>
        private void RefuseLockedDeletes()
        {
            foreach (StepDef step in _steps.Where(s => s.Rule.Kind == StepKind.Delete && s.References.Count == 0))
            {
                List<long> ids = step.Args["element_ids"] is JsonValue list && list.Kind == JsonKind.Array
                    ? list.Items.Where(v => v.AsInt64.HasValue).Select(v => v.AsInt64!.Value).Distinct().ToList()
                    : new List<long>();
                try
                {
                    EditTools.RefuseLocked(_context, _context.Backend.DescribeElements(ids, withDependents: true).Where(e => e != null).Select(e => e!));
                }
                catch (ToolException ex)
                {
                    throw new ToolException(RunStepsErrors.AtStepRolledBack(step.Index, step.Spec.Name, ex.Message), ex);
                }
            }
        }

        // ----- Xem trước -----

        private WriteIntent PreviewIntent()
        {
            var lines = new List<string>(Math.Min(_steps.Count, ToolLimits.MaxStepLinesShown));
            foreach (StepDef step in _steps.Take(ToolLimits.MaxStepLinesShown))
            {
                lines.Add("Bước " + Num(step.Index) + "/" + Num(_steps.Count) + ": " + step.Display + KindNote(step));
            }

            if (_steps.Count > lines.Count)
            {
                lines.Add("… và " + Num(_steps.Count - lines.Count) + " bước nữa");
            }

            return new WriteIntent(RunStepsTools.RunSteps, _steps.Count, false,
                "Chạy " + Num(_steps.Count) + " bước liền một lượt (cả lượt là một bước Ctrl+Z).", lines, null, WriteScope.Group).WithStepLines(lines);
        }

        private static string KindNote(StepDef step) =>
            step.Rule.Kind == StepKind.Delete ? " (xoá, sẽ hỏi lại)" : step.Rule.Kind == StepKind.Edit ? " (sửa phần tử có sẵn)" : string.Empty;

        // ----- Chạy thử -----

        private sealed class DryRunResult
        {
            public CreationPlan? Plan { get; set; }

            /// <summary>Số phần tử mỗi bước tạo mới sẽ tạo (theo số đo thật nếu đo được), cho thẻ.</summary>
            public Dictionary<int, int> PerStep { get; } = new Dictionary<int, int>();
        }

        private DryRunResult DryRun(RunStepsGate gate)
        {
            var result = new DryRunResult();
            var outputs = new Dictionary<string, StepOutput>(StringComparer.Ordinal);
            var counts = new List<KeyValuePair<string, int>>();
            long total = 0;
            IToolProgressDetail? progress = _context.Progress as IToolProgressDetail;
            progress?.CountUnit("steps");
            progress?.SetLabel("kiểm tra trước");
            _context.Progress.Begin(_steps.Count);

            foreach (StepDef step in _steps)
            {
                // Bước sửa / xoá không chạy ở lượt chạy thử (đang chạy mà mô hình thật có thể đổi nếu hoàn tác hỏng); chúng không tạo phần tử mới.
                if (step.Rule.Kind != StepKind.Create)
                {
                    continue;
                }

                progress?.SetLabel("kiểm tra trước: " + step.Display);
                _context.Progress.Checkpoint(step.Index - 1);
                gate.BeginStep(StepKind.Create);
                IReadOnlyCollection<long>? before = _context.Backend.ModelElementIds();
                JsonValue stepResult = Execute(step, gate, outputs, planning: true, out _);
                int? measured = ToolContext.NewElementCount(before, _context.Backend.ModelElementIds());
                WriteIntent? intent = gate.LastIntent;
                int declared = intent == null ? 0 : (intent.Plan != null ? intent.Plan.Total : intent.ElementCount);
                int count = Math.Max(Math.Max(declared, 0), measured ?? 0);
                result.PerStep[step.Index] = count;
                if (count > 0)
                {
                    counts.Add(new KeyValuePair<string, int>(step.Rule.PlanLabel!, count));
                    total += count;
                }

                outputs[step.Name] = new StepOutput(stepResult, StepReferences.ExtractIds(stepResult));
                if (total > SafetyLimits.MaxPlanElements)
                {
                    // Đã quá trần cứng của kế hoạch: dừng đếm. Cổng an toàn sẽ từ chối (không hỏi) và Claude được dặn chia nhỏ.
                    break;
                }
            }

            result.Plan = counts.Count == 0 ? null : CreationPlan.Create(MergeLabels(counts));
            return result;
        }

        /// <summary>Gộp nhãn trùng; quá <see cref="SafetyLimits.MaxPlanItems"/> loại khác nhau thì dồn phần dư vào <see cref="RunStepsCatalog.OtherLabel"/>.</summary>
        private static List<KeyValuePair<string, int>> MergeLabels(List<KeyValuePair<string, int>> counts)
        {
            var merged = new List<KeyValuePair<string, int>>();
            foreach (KeyValuePair<string, int> pair in counts)
            {
                int index = merged.FindIndex(m => string.Equals(m.Key, pair.Key, StringComparison.Ordinal));
                if (index >= 0)
                {
                    merged[index] = new KeyValuePair<string, int>(pair.Key, SafeAdd(merged[index].Value, pair.Value));
                    continue;
                }

                string label = pair.Key;
                bool newLabelWouldOverflow = merged.Count >= SafetyLimits.MaxPlanItems - 1 && !string.Equals(label, RunStepsCatalog.OtherLabel, StringComparison.Ordinal);
                if (newLabelWouldOverflow)
                {
                    label = RunStepsCatalog.OtherLabel;
                    int other = merged.FindIndex(m => string.Equals(m.Key, label, StringComparison.Ordinal));
                    if (other >= 0)
                    {
                        merged[other] = new KeyValuePair<string, int>(label, SafeAdd(merged[other].Value, pair.Value));
                        continue;
                    }
                }

                merged.Add(new KeyValuePair<string, int>(label, pair.Value));
            }

            return merged;
        }

        private static int SafeAdd(int a, int b) => (int)Math.Min(int.MaxValue, (long)a + b);

        private List<string> StepLines(DryRunResult dry)
        {
            var lines = new List<string>();
            foreach (StepDef step in _steps.Take(ToolLimits.MaxStepLinesShown))
            {
                string line = "Bước " + Num(step.Index) + "/" + Num(_steps.Count) + ": " + step.Display;
                if (dry.PerStep.TryGetValue(step.Index, out int count) && count > 0)
                {
                    line += " (+" + Num(count) + ")";
                }
                else if (step.Rule.Kind != StepKind.Create)
                {
                    line += KindNote(step);
                }

                lines.Add(line);
            }

            if (_steps.Count > lines.Count)
            {
                lines.Add("… và " + Num(_steps.Count - lines.Count) + " bước nữa");
            }

            return lines;
        }

        // ----- Chạy thật -----

        private List<StepRun> RunForReal(RunStepsGate gate)
        {
            var outputs = new Dictionary<string, StepOutput>(StringComparer.Ordinal);
            var runs = new List<StepRun>(_steps.Count);
            IToolProgressDetail? progress = _context.Progress as IToolProgressDetail;
            progress?.CountUnit("steps");
            progress?.SetLabel(null);
            _context.Progress.Begin(_steps.Count);
            foreach (StepDef step in _steps)
            {
                progress?.SetLabel(step.Display);
                _context.Progress.Checkpoint(step.Index - 1);
                gate.BeginStep(step.Rule.Kind);
                bool creates = step.Rule.Kind == StepKind.Create;
                IReadOnlyCollection<long>? before = creates ? null : _context.Backend.ModelElementIds();
                JsonValue result = Execute(step, gate, outputs, planning: false, out IReadOnlyList<string> stepWarnings);
                if (!creates)
                {
                    int? created = ToolContext.NewElementCount(before, _context.Backend.ModelElementIds());
                    if (created.HasValue && created.Value > 0)
                    {
                        throw new ToolException(RunStepsErrors.AtStep(step.Index, step.Spec.Name, RunStepsErrors.EditCreatedElements));
                    }
                }

                List<long> ids = StepReferences.ExtractIds(result);
                outputs[step.Name] = new StepOutput(result, ids);
                runs.Add(new StepRun(step, result, ids, stepWarnings));
            }

            _context.Progress.Checkpoint(_steps.Count);
            return runs;
        }

        // ----- Một bước -----

        /// <summary>
        /// Chạy MỘT bước đúng như <see cref="ToolService"/> chạy một lệnh: thay tham chiếu, chuẩn hoá điểm, kiểm lược đồ, <c>Prepare</c>, rồi chạy với
        /// ngữ cảnh riêng của bước (cổng <paramref name="gate"/>, mỗi bước một <see cref="ToolContext"/> nên mỗi bước ghi đúng một lần).
        /// Lỗi nào cũng được gắn "Step N (lệnh): …" và nói rõ cả nhóm đã hoàn tác.
        /// </summary>
        private JsonValue Execute(StepDef step, RunStepsGate gate, Dictionary<string, StepOutput> outputs, bool planning, out IReadOnlyList<string> warnings)
        {
            warnings = new string[0];
            string tool = step.Spec.Name;
            try
            {
                JsonValue args = step.References.Count == 0
                    ? step.Args
                    : StepReferences.Resolve(step.Args, "steps[" + Num(step.Index - 1) + "].args", outputs);
                JsonValue normalized = step.Spec.Schema.Normalize(args);
                Schema.Check(step.Spec.Schema, normalized);
                Func<ToolContext, JsonValue> work = step.Spec.Prepare(normalized);
                var stepContext = new ToolContext(_context.Backend, gate, step.Spec)
                {
                    Catalog = _context.Catalog,
                    Progress = new StepProgress(_context.Progress, step.Index - 1),
                };
                JsonValue stepResult = work(stepContext);
                warnings = stepContext.LastWriteWarnings;
                return stepResult;
            }
            catch (ToolCancelledException)
            {
                throw;
            }
            catch (SafetyRefusalException ex)
            {
                string message = RunStepsErrors.AtStepRolledBack(step.Index, tool, ex.Message);
                throw new SafetyRefusalException(planning ? RunStepsErrors.Planning(message) : message, ex.DeclinedByUser);
            }
            catch (ToolException ex)
            {
                string message = RunStepsErrors.AtStepRolledBack(step.Index, tool, ex.Message);
                throw new ToolException(planning ? RunStepsErrors.Planning(message) : message, ex);
            }
        }

        /// <summary>Tiến độ truyền cho lệnh của một bước: không đặt lại tổng của cả nhóm, chỉ kiểm cờ Dừng (rollback cả nhóm).</summary>
        private sealed class StepProgress : IToolProgress
        {
            private readonly IToolProgressDetail? _parent;
            private readonly int _stepIndex;

            public StepProgress(IToolProgress parent, int stepIndex)
            {
                _parent = parent as IToolProgressDetail;
                _stepIndex = stepIndex;
            }

            public void Begin(int total)
            {
            }

            public void Checkpoint(int done) => _parent?.ThrowIfCancelled(_stepIndex);
        }

        // ----- Kết quả -----

        private JsonValue BuildResult(WriteOutcome<List<StepRun>> outcome, CreationPlan? plan)
        {
            JsonValue list = JsonValue.NewArray();
            foreach (StepRun run in outcome.Value)
            {
                JsonValue item = JsonValue.NewObject()
                    .Add("step", run.Step.Index)
                    .Add("as", run.Step.Name)
                    .Add("tool", run.Step.Spec.Name);
                if (run.Step.Label != null)
                {
                    item.Add("label", run.Step.Label);
                }

                foreach (KeyValuePair<string, JsonValue> pair in run.Result.Properties)
                {
                    if (pair.Key == "undo" || pair.Key.StartsWith("warnings", StringComparison.Ordinal) || item.ContainsKey(pair.Key))
                    {
                        continue;
                    }

                    switch (pair.Value.Kind)
                    {
                        case JsonKind.Number:
                        case JsonKind.Boolean:
                            item.Add(pair.Key, pair.Value);
                            break;
                        case JsonKind.String:
                            string text = pair.Value.AsString!;
                            item.Add(pair.Key, text.Length > ToolLimits.MaxStepLabelChars * 2 ? text.Substring(0, ToolLimits.MaxStepLabelChars * 2) + "…" : text);
                            break;
                        case JsonKind.Array:
                            item.Add(pair.Key + "_count", pair.Value.Count);
                            break;
                    }
                }

                JsonValue ids = JsonValue.NewArray();
                foreach (long id in run.Ids.Take(ToolLimits.MaxStepIdsShown))
                {
                    ids.Append(JsonValue.From(id));
                }

                item.Add("ids", ids);
                if (run.Ids.Count > ToolLimits.MaxStepIdsShown)
                {
                    item.Add("ids_total", run.Ids.Count);
                }

                if (run.Warnings.Count > 0)
                {
                    item.Add("warnings_count", run.Warnings.Count);
                }

                list.Append(item);
            }

            // Cảnh báo Revit của mọi bước gom thành MỘT danh sách (không trùng chữ) có trần cho cả lệnh; mỗi bước chỉ báo số cảnh báo của nó.
            List<string> warnings = outcome.Warnings.Concat(outcome.Value.SelectMany(r => r.Warnings)).Distinct(StringComparer.Ordinal).ToList();
            JsonValue body = JsonValue.NewObject()
                .Add("steps_run", outcome.Value.Count)
                .Add("new_elements_planned", plan?.Total ?? 0)
                .Add("steps", list);
            return DrawTools.Result(RunStepsTools.RunSteps, warnings, body);
        }

        private static string Num(int value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
