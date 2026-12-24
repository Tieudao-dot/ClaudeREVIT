using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AIchatREVIT.Json;

namespace AIchatREVIT.Tools.Core
{
    /// <summary>
    /// Đợt LV1, luồng "Gộp bước" (11/12/2026): nhóm lệnh <c>lv1-rs-run-steps</c> gồm <c>run_steps</c>: chạy 2 đến 40 lệnh có sẵn trong MỘT
    /// <c>TransactionGroup</c> (một bước Ctrl+Z cho cả nhà), lỗi thì hoàn tác cả nhóm. Cách chạy ở <see cref="RunStepsRunner"/>; luật cổng ở
    /// <see cref="RunStepsGate"/>; danh sách lệnh được phép ở <see cref="RunStepsCatalog"/>. Đăng ký ở <see cref="ToolGroups"/> (<c>// lv1-rs:</c>).
    /// </summary>
    internal static class RunStepsTools
    {
        public const string RunSteps = "run_steps";

        public const string GroupName = "lv1-rs-run-steps";

        public static readonly IToolGroup Group = new ToolGroup(GroupName, new ToolEntry(RunSteps, "Chạy nhiều bước một lượt", Create));

        /// <summary>
        /// Các lệnh làm được một bước, dựng lười (lần dùng đầu) từ nhóm lệnh đã đăng ký TRỪ chính nhóm này: <c>run_steps</c> không làm được bước
        /// của chính nó (không lồng), và dựng lười để khỏi đệ quy khi danh mục đang dựng.
        /// </summary>
        private static readonly Lazy<IReadOnlyDictionary<string, ToolSpec>> StepSpecs = new Lazy<IReadOnlyDictionary<string, ToolSpec>>(() =>
            ToolCatalog.Create(ToolGroups.All.Where(g => !string.Equals(g.Name, GroupName, StringComparison.Ordinal)))
                .Where(t => t.Writes && RunStepsCatalog.TryGet(t.Name, out _))
                .ToDictionary(t => t.Name, StringComparer.Ordinal));

        /// <summary>Lệnh làm bước theo tên (chỉ lệnh có trong <see cref="RunStepsCatalog"/> và có trong danh mục), hoặc null.</summary>
        internal static ToolSpec? StepSpec(string name) => name != null && StepSpecs.Value.TryGetValue(name, out ToolSpec? spec) ? spec : null;

        public static ToolSpec Create() => Create(StepSet.Core);

        /// <summary><c>run_steps</c> với tập lệnh làm bước cho trước (lõi, cộng lệnh của các gói đang bật).</summary>
        internal static ToolSpec Create(StepSet set)
        {
            ObjectSchema step = new ObjectSchema()
                .Required("tool", new StringSchema("The command to run for this step.", 1, ToolLimits.MaxNameLength, set.AllowedTools))
                .Required("args", new FreeObjectSchema("That command's own arguments, exactly as you would pass them when calling it alone. A string value that is only a reference "
                    + "\"$<step name>.ids[0]\" is replaced by that earlier step's result before this step runs."))
                .Optional("as", new StringSchema("Name for this step so later steps can refer to it (lowercase letters, digits, underscore; starts with a letter). Default: step1, step2… by position.",
                    1, ToolLimits.MaxStepNameChars))
                .Optional("label", new StringSchema("Short description shown to the user as progress (for example \"walls, storey 2\").", 1, ToolLimits.MaxStepLabelChars));
            ObjectSchema schema = new ObjectSchema()
                .Required("steps", new ArraySchema("The steps, run in order.", step, ToolLimits.MinRunSteps, ToolLimits.MaxRunSteps));

            return new ToolSpec(
                RunSteps,
                "Run " + ToolLimits.MinRunSteps.ToString(CultureInfo.InvariantCulture) + " to " + ToolLimits.MaxRunSteps.ToString(CultureInfo.InvariantCulture)
                + " existing commands in ONE call and ONE undo step (one Ctrl+Z undoes all): build a storey or a house at once. Each step is {tool, args}: tool is an "
                + "allowed command (see the schema), args are that command's own arguments. A later step may use an earlier result: a string value that is only "
                + "\"$<name>.ids[0]\" (first element id the step created), \"$<name>.ids\" (all of them) or \"$<name>.result.<key>[<index>]\" (a field of its full "
                + "result) is replaced by the real value; name a step with \"as\" (default step1, step2...). Only create / place / copy steps can be referenced. "
                + "The user approves ONE card listing all new elements; deleting or editing existing ones still asks. Any failure, refusal or stop rolls back the WHOLE "
                + "call; the error names the step: fix it and call again.",
                schema,
                writes: true,
                destructive: false,
                prepare: args =>
                {
                    List<StepDef> steps = ParseSteps(args, set);
                    return context => new RunStepsRunner(context, steps).Run();
                });
        }

        /// <summary>
        /// Đọc và kiểm CẤU TRÚC các bước (chạy trên luồng nền, không đụng Revit): lệnh được phép, tên bước, tham chiếu chỉ tới bước tạo mới đứng
        /// trước. Bước không có tham chiếu còn được kiểm tham số theo lược đồ của lệnh ngay từ đầu, để lỗi gõ sai báo trước khi làm gì.
        /// </summary>
        internal static List<StepDef> ParseSteps(JsonValue args) => ParseSteps(args, StepSet.Core);

        internal static List<StepDef> ParseSteps(JsonValue args, StepSet set)
        {
            JsonValue items = args["steps"];
            var defs = new List<StepDef>(items.Items.Count);
            var names = new Dictionary<string, StepDef>(StringComparer.Ordinal);
            for (int i = 0; i < items.Items.Count; i++)
            {
                JsonValue item = items.Items[i];
                int index = i + 1;
                string at = "steps[" + i.ToString(CultureInfo.InvariantCulture) + "]";
                string tool = item["tool"].AsString ?? string.Empty;
                if (string.Equals(tool, RunSteps, StringComparison.Ordinal))
                {
                    throw new ToolException(at + ".tool: run_steps cannot contain another run_steps. Nothing was changed.");
                }

                if (!set.TryGet(tool, out StepRule rule))
                {
                    throw new ToolException(at + ".tool: \"" + tool + "\" cannot be a step of run_steps. Allowed: " + string.Join(", ", set.AllowedTools) + ". Nothing was changed.");
                }

                ToolSpec spec = set.Spec(tool)
                    ?? throw new ToolException(at + ".tool: \"" + tool + "\" is not available in this build. Nothing was changed.");
                JsonValue stepArgs = item["args"];
                if (stepArgs.ToJson().Length > ToolLimits.MaxStepArgsChars)
                {
                    throw new ToolException(at + ".args: too large (more than " + ToolLimits.MaxStepArgsChars.ToString(CultureInfo.InvariantCulture)
                        + " characters). Split the work into more steps. Nothing was changed.");
                }

                string name = item["as"].AsString?.Trim() ?? "step" + index.ToString(CultureInfo.InvariantCulture);
                if (!StepReferences.IsValidName(name))
                {
                    throw new ToolException(at + ".as: \"" + name + "\" is not a valid step name (lowercase letters, digits and underscore, starting with a letter, at most "
                        + ToolLimits.MaxStepNameChars.ToString(CultureInfo.InvariantCulture) + " characters). Nothing was changed.");
                }

                if (names.ContainsKey(name))
                {
                    throw new ToolException(at + ".as: the step name \"" + name + "\" is used twice. Nothing was changed.");
                }

                string? label = item["label"].AsString;
                label = label == null ? null : OneLineText.Flatten(label).Trim();
                if (string.IsNullOrEmpty(label))
                {
                    label = null;
                }

                List<StepReference> references = StepReferences.Find(stepArgs, at + ".args");
                foreach (StepReference reference in references)
                {
                    if (!names.TryGetValue(reference.Step, out StepDef? target))
                    {
                        throw new ToolException(at + ".args: " + reference + " refers to \"" + reference.Step + "\", which is not an EARLIER step. Nothing was changed.");
                    }

                    if (target.Rule.Kind != StepKind.Create)
                    {
                        throw new ToolException(at + ".args: " + reference + " refers to step \"" + reference.Step + "\" (" + target.Spec.Name
                            + "), which edits existing elements. Only create_* / place_* / copy_elements steps can be referenced. Nothing was changed.");
                    }
                }

                var def = new StepDef(index, spec, rule, name, label, stepArgs, references);
                if (references.Count == 0)
                {
                    // Không có tham chiếu: kiểm tham số theo lược đồ của lệnh ngay bây giờ (lỗi gõ sai báo sớm, trước mọi lần chạy).
                    try
                    {
                        JsonValue normalized = spec.Schema.Normalize(stepArgs);
                        Schema.Check(spec.Schema, normalized);
                        spec.Prepare(normalized);
                    }
                    catch (ToolException ex)
                    {
                        throw new ToolException(RunStepsErrors.AtStep(index, tool, ex.Message), ex);
                    }
                }

                defs.Add(def);
                names[name] = def;
            }

            return defs;
        }
    }
}
