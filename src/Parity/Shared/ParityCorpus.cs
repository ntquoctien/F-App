using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace Meowdoku.Generation.Parity
{
    // Shared by the pre-extraction Unity capture, post-extraction Unity tests,
    // and the external console runner. This contains no generator implementation.
    public static class ParityCorpus
    {
        public static SortedDictionary<string, string> Capture()
        {
            var records = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var seed in new[] { 20260907, 7788 })
            for (var size = 6; size <= 12; size++)
            for (var tier = 1; tier <= 4; tier++)
            {
                var search = NewSearch(size, (DifficultyRank)tier, seed);
                Complete(search);
                if (!search.Result.Success)
                    throw new InvalidOperationException($"Baseline matrix failed: {size}/R{tier}/{seed}: {search.Result.FailureDetail}");
                Add(records, $"matrix-{seed}-{size}-R{tier}", Snapshot(search));
            }

            // Ordered batch with non-empty repository signature input and shared
            // diversity state. Capture both input and output state per request.
            var existing = NewSearch(7, DifficultyRank.R4, 20260907);
            Complete(existing);
            var signatures = new HashSet<string>(new[] { existing.Result.Signature }, StringComparer.Ordinal);
            var usage = new LogicBlueprintFamilyUsageState();
            for (var index = 0; index < 8; index++)
            {
                var inputUsage = StableSnapshot.Serialize(usage);
                var inputSignatures = signatures.OrderBy(x => x, StringComparer.Ordinal).ToArray();
                var seed = index == 0 ? 20260907 : DeterministicRandom.DeriveSeed(20260907, index);
                var search = NewSearch(7 + index % 2, DifficultyRank.R4, seed, signatures: signatures, usage: usage);
                Complete(search);
                Add(records, $"batch-{index:D2}", new
                {
                    RequestOrder = index, InputUsage = inputUsage, InputSignatures = inputSignatures,
                    Result = Snapshot(search), OutputUsage = usage
                });
                if (search.Result.Success) signatures.Add(search.Result.Signature);
            }

            var shortBudget = new LogicFirstSearchBudget(1, 1, 1, 1, 256, 0, 32);
            Record("invalid-size", NewSearch(5, DifficultyRank.R1, 42));
            Record("invalid-target-R5", NewSearch(6, DifficultyRank.R5, 42));
            Record("invalid-budget", NewSearch(6, DifficultyRank.R1, 42, budget: default(LogicFirstSearchBudget)));
            Record("operation-budget", NewSearch(6, DifficultyRank.R1, 42,
                budget: new LogicFirstSearchBudget(1, 1, 1, 1, 256, 0, 1)));
            Record("quality-rejection", NewSearch(6, DifficultyRank.R1, 42, budget: shortBudget, quality: 2f));
            Record("exact-budget", NewSearch(6, DifficultyRank.R4, 42, budget: shortBudget, nodes: 1));
            var cancelled = NewSearch(6, DifficultyRank.R4, 42);
            cancelled.Cancel();
            Record("cancelled", cancelled);
            var uninterrupted = NewSearch(8, DifficultyRank.R3, 42);
            Complete(uninterrupted);
            var paused = NewSearch(8, DifficultyRank.R3, 42);
            paused.Step(); paused.Pause(); paused.Step(100); paused.Resume(); Complete(paused);
            if (StableSnapshot.Serialize(Snapshot(paused)) != StableSnapshot.Serialize(Snapshot(uninterrupted)))
                throw new InvalidOperationException("Pause/resume changed generation.");
            Add(records, "pause-resume", Snapshot(paused));

            var rows = Enumerable.Range(0, 16).Select(x => x / 4).ToArray();
            Add(records, "exact-multiple", IndependentSolutionCounter.Count(4, rows, new SolverLimits(4000000, 4)));
            Add(records, "exact-no-solution", IndependentSolutionCounter.Count(2, new[] { 0, 0, 1, 1 }, new SolverLimits(4000000, 2)));
            Add(records, "exact-invalid", IndependentSolutionCounter.Count(4, new[] { -1 }, new SolverLimits(4000000, 4)));
            Add(records, "exact-limit", IndependentSolutionCounter.Count(4, rows, new SolverLimits(1, 4)));
            Add(records, "human-stalled", HumanDifficultyEvaluator.Evaluate(4, rows, HumanBudget(), DifficultyRank.R4));
            Add(records, "blueprint-library", LogicBlueprintFamilyRegistry.All);
            return records;

            void Record(string name, LogicFirstGenerationSearch search)
            {
                Complete(search);
                Add(records, name, Snapshot(search));
            }
        }

        public static LogicFirstGenerationSearch NewSearch(int size, DifficultyRank tier, int seed,
            ISet<string> signatures = null, LogicBlueprintFamilyUsageState usage = null,
            LogicFirstSearchBudget? budget = null, float quality = .35f, int nodes = 4000000)
        {
            var limits = new SolverLimits(nodes, size);
            return new LogicFirstGenerationSearch(size, tier, seed,
                budget ?? LogicFirstSearchBudget.Default(size),
                new GenerationSolverBudgets(limits, limits, limits, HumanBudget()),
                quality, .20f, signatures, 0, usage);
        }

        private static HumanSolverBudgetProfile HumanBudget() =>
            new HumanSolverBudgetProfile(4000000, 4000000, 4000000, 2048, 2);

        private static void Complete(LogicFirstGenerationSearch search)
        {
            for (var step = 0; !search.IsFinished && step < 100000; step++) search.Step(2);
            if (!search.IsFinished) throw new InvalidOperationException("Parity search did not terminate.");
        }

        private static object Snapshot(LogicFirstGenerationSearch search)
        {
            var r = search.Result;
            var d = r.Data;
            return new
            {
                r.Success, r.Failure, r.FailureDetail,
                Data = d == null ? null : new
                {
                    Width = d.BoardSize.x, Height = d.BoardSize.y, d.RegionIds,
                    d.SolutionCats, d.InitialCats, d.ActualDifficulty, d.TargetDifficulty,
                    d.DifficultyMatchMode, d.MinimumDifficulty, d.MaximumDifficulty,
                    d.LevelIndex, d.EvaluationProfileVersion, d.SdkDifficultyTarget, d.Seed
                },
                r.HumanSolve, r.Evaluation, r.BlueprintId, r.FamilyId, r.FamilyVersion,
                r.BlueprintLibraryVersion, r.AlgorithmVersion, r.Signature, r.Statistics,
                r.R4Analysis, search.Progress,
                Exact = d == null ? null : IndependentSolutionCounter.Count(d.BoardSize.x, d.RegionIds, new SolverLimits(4000000, d.BoardSize.x))
            };
        }

        private static void Add(IDictionary<string, string> target, string name, object value) =>
            target.Add(name, StableSnapshot.Serialize(value));

        public static int WriteBaseline(string folder)
        {
            Directory.CreateDirectory(folder);
            var records = Capture();
            foreach (var item in records)
            {
                var path = Path.Combine(folder, item.Key + ".golden.json");
                if (File.Exists(path)) throw new InvalidOperationException("Golden files are immutable: " + path);
                File.WriteAllText(path, item.Value + "\n", new UTF8Encoding(false));
            }
            return records.Count;
        }

        public static IReadOnlyList<string> Verify(string folder)
        {
            var errors = new List<string>();
            var actual = Capture();
            foreach (var item in actual)
            {
                var path = Path.Combine(folder, item.Key + ".golden.json");
                if (!File.Exists(path)) { errors.Add("Missing baseline: " + item.Key); continue; }
                if (File.ReadAllText(path).TrimEnd('\r', '\n') != item.Value)
                {
                    errors.Add("Parity mismatch: " + item.Key);
                    var diagnostics = Path.Combine(folder, "actual~");
                    Directory.CreateDirectory(diagnostics);
                    File.WriteAllText(Path.Combine(diagnostics, item.Key + ".json"), item.Value);
                }
            }
            var files = Directory.GetFiles(folder, "*.golden.json");
            if (files.Length != actual.Count) errors.Add($"Corpus count: expected {files.Length}, actual {actual.Count}.");
            return errors;
        }
    }

    public static class StableSnapshot
    {
        // Float bits are compared exactly across runtimes. Wall-clock elapsed
        // time is deliberately excluded; all deterministic counters remain.
        public static string Serialize(object value)
        {
            var builder = new StringBuilder();
            Write(builder, value);
            return builder.ToString();
        }

        private static void Write(StringBuilder b, object value)
        {
            if (value == null) { b.Append("null"); return; }
            var type = value.GetType();
            if (value is string s) { Quote(b, s); return; }
            if (type.IsEnum) { Quote(b, value.ToString()); return; }
            if (value is bool flag) { b.Append(flag ? "true" : "false"); return; }
            if (value is float f) { Quote(b, "f32:" + BitConverter.ToInt32(BitConverter.GetBytes(f), 0).ToString("X8")); return; }
            if (value is double d) { Quote(b, "f64:" + BitConverter.DoubleToInt64Bits(d).ToString("X16")); return; }
            if (type.IsPrimitive || value is decimal) { b.Append(Convert.ToString(value, CultureInfo.InvariantCulture)); return; }
            if (value is IDictionary dictionary)
            {
                var entries = new SortedDictionary<string, object>(StringComparer.Ordinal);
                foreach (DictionaryEntry entry in dictionary) entries.Add(Convert.ToString(entry.Key, CultureInfo.InvariantCulture), entry.Value);
                WriteMembers(b, entries); return;
            }
            if (value is IEnumerable sequence)
            {
                b.Append('['); var first = true;
                foreach (var item in sequence) { if (!first) b.Append(','); first = false; Write(b, item); }
                b.Append(']'); return;
            }
            var members = new SortedDictionary<string, object>(StringComparer.Ordinal);
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance)) members[field.Name] = field.GetValue(value);
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                if (property.CanRead && property.GetIndexParameters().Length == 0 && property.Name != "ElapsedMilliseconds")
                    members[property.Name] = property.GetValue(value);
            WriteMembers(b, members);
        }

        private static void WriteMembers(StringBuilder b, IEnumerable<KeyValuePair<string, object>> members)
        {
            b.Append('{'); var first = true;
            foreach (var member in members)
            {
                if (!first) b.Append(','); first = false;
                Quote(b, member.Key); b.Append(':'); Write(b, member.Value);
            }
            b.Append('}');
        }

        private static void Quote(StringBuilder b, string s)
        {
            b.Append('"');
            foreach (var c in s)
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 32) b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            b.Append('"');
        }
    }
}
