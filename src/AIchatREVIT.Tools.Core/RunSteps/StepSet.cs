using System;
using System.Collections.Generic;
using System.Linq;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Tập lệnh được làm bước của một <c>run_steps</c>: danh sách lõi (<see cref="RunStepsCatalog"/>), cộng lệnh các gói đang bật khai
    /// bằng <see cref="PackStep"/> (việc B2). Bước xoá chỉ có ở lõi.
    /// </summary>
    internal sealed class StepSet
    {
        public static readonly StepSet Core = new StepSet(RunStepsCatalog.AllRules, RunStepsCatalog.AllowedTools, RunStepsTools.StepSpec);

        private readonly IReadOnlyDictionary<string, StepRule> _rules;
        private readonly Func<string, ToolSpec?> _spec;

        private StepSet(IReadOnlyDictionary<string, StepRule> rules, IReadOnlyList<string> allowed, Func<string, ToolSpec?> spec)
        {
            _rules = rules;
            AllowedTools = allowed;
            _spec = spec;
        }

        public IReadOnlyList<string> AllowedTools { get; }

        public bool TryGet(string tool, out StepRule rule)
        {
            if (tool != null && _rules.TryGetValue(tool, out StepRule? found))
            {
                rule = found;
                return true;
            }

            rule = null!;
            return false;
        }

        public ToolSpec? Spec(string tool) => _spec(tool);

        /// <summary>Lõi cộng bước của <paramref name="packs"/>; không gói nào khai bước thì trả chính <see cref="Core"/>.</summary>
        /// <param name="packTools">Lệnh đã dựng của mọi gói, theo tên.</param>
        public static StepSet With(IReadOnlyList<ToolPack> packs, IReadOnlyDictionary<string, ToolSpec> packTools)
        {
            List<PackStep> steps = packs.SelectMany(p => p.Steps).ToList();
            if (steps.Count == 0)
            {
                return Core;
            }

            var rules = RunStepsCatalog.AllRules.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            var allowed = new List<string>(RunStepsCatalog.AllowedTools);
            var specs = new Dictionary<string, ToolSpec>(StringComparer.Ordinal);
            foreach (PackStep step in steps)
            {
                ToolSpec spec = packTools[step.Tool];
                // Lệnh xuất ghi file ra đĩa: lượt chạy thử của run_steps sẽ ghi thật, không hoàn tác được.
                if (!spec.Writes || spec.Destructive || step.Tool.StartsWith("export_", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("Lệnh " + step.Tool + " của gói không làm bước run_steps được (chỉ lệnh ghi mô hình, không phá, không xuất file).");
                }

                rules.Add(step.Tool, new StepRule(step.PlanLabel == null ? StepKind.Edit : StepKind.Create, step.PlanLabel));
                allowed.Add(step.Tool);
                specs.Add(step.Tool, spec);
            }

            return new StepSet(rules, allowed, name => specs.TryGetValue(name, out ToolSpec? found) ? found : Core.Spec(name));
        }
    }
}
