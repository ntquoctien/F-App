using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace Meowdoku.Generation
{
    public sealed class LogicFirstBenchmarkCell
    {
        public int Size { get; }
        public DifficultyRank Tier { get; }
        public int Requested { get; }
        public int LogicFirstAccepted { get; }
        public int LegacyAccepted { get; }
        public double LogicFirstP50Ms { get; }
        public double LogicFirstP90Ms { get; }
        public double LogicFirstP95Ms { get; }
        public double LegacyP50Ms { get; }
        public double LegacyP90Ms { get; }
        public double LegacyP95Ms { get; }
        public double LogicFirstMeanMs { get; }
        public double LegacyMeanMs { get; }
        public int DistinctLogicFirstSignatures { get; }
        public int BlueprintAttempts { get; }
        public int CatPlacementAttempts { get; }
        public int RegionCompletionAttempts { get; }
        public int RepairAttempts { get; }
        public int LowerTierLeaks { get; }
        public int StructuralFailures { get; }
        public int NotUniqueFailures { get; }
        public int TooEasyFailures { get; }
        public int TooHardFailures { get; }
        public int StalledFailures { get; }

        public LogicFirstBenchmarkCell(
            int size, DifficultyRank tier, int requested,
            int logicAccepted, int legacyAccepted,
            IReadOnlyList<double> logicTimes,
            IReadOnlyList<double> legacyTimes,
            int distinct, int blueprintAttempts, int catPlacements,
            int completions, int repairAttempts, int lowerTierLeaks,
            int structuralFailures, int notUniqueFailures,
            int tooEasyFailures, int tooHardFailures, int stalledFailures)
        {
            Size = size; Tier = tier; Requested = requested;
            LogicFirstAccepted = logicAccepted;
            LegacyAccepted = legacyAccepted;
            LogicFirstP50Ms = Percentile(logicTimes, 0.50);
            LogicFirstP90Ms = Percentile(logicTimes, 0.90);
            LogicFirstP95Ms = Percentile(logicTimes, 0.95);
            LegacyP50Ms = Percentile(legacyTimes, 0.50);
            LegacyP90Ms = Percentile(legacyTimes, 0.90);
            LegacyP95Ms = Percentile(legacyTimes, 0.95);
            LogicFirstMeanMs = logicTimes.Count == 0 ? 0d : logicTimes.Average();
            LegacyMeanMs = legacyTimes.Count == 0 ? 0d : legacyTimes.Average();
            DistinctLogicFirstSignatures = distinct;
            BlueprintAttempts = blueprintAttempts;
            CatPlacementAttempts = catPlacements;
            RegionCompletionAttempts = completions;
            RepairAttempts = repairAttempts;
            LowerTierLeaks = lowerTierLeaks;
            StructuralFailures = structuralFailures;
            NotUniqueFailures = notUniqueFailures;
            TooEasyFailures = tooEasyFailures;
            TooHardFailures = tooHardFailures;
            StalledFailures = stalledFailures;
        }

        private static double Percentile(
            IReadOnlyList<double> source,
            double percentile)
        {
            if (source == null || source.Count == 0) return 0d;
            var values = source.OrderBy(value => value).ToArray();
            var index = (int)Math.Ceiling(percentile * values.Length) - 1;
            return values[Math.Max(0, Math.Min(values.Length - 1, index))];
        }
    }

    public static class LogicFirstBenchmarkRunner
    {
        public static IReadOnlyList<LogicFirstBenchmarkCell> Run(
            int requestsPerCell,
            int baseSeed = 240811)
        {
            var results = new List<LogicFirstBenchmarkCell>();
            for (var size = 7; size <= 12; size++)
            for (var tier = DifficultyRank.R1;
                 tier <= DifficultyRank.R4; tier++)
                results.Add(RunCell(size, tier,
                    Math.Max(1, requestsPerCell), baseSeed));
            return results;
        }

        public static string RunCsv(int requestsPerCell, int baseSeed = 240811)
        {
            var lines = new List<string>
            {
                "size,tier,requested,logicAccepted,legacyAccepted," +
                "logicP50Ms,logicP90Ms,logicP95Ms,legacyP50Ms," +
                "legacyP90Ms,legacyP95Ms,logicMeanMs,legacyMeanMs," +
                "distinct,blueprints,catPlacements,completions,repairs," +
                "leaks,structural,notUnique,tooEasy,tooHard,stalled"
            };
            foreach (var cell in Run(requestsPerCell, baseSeed))
                lines.Add(string.Join(",",
                    cell.Size, cell.Tier, cell.Requested,
                    cell.LogicFirstAccepted, cell.LegacyAccepted,
                    F(cell.LogicFirstP50Ms), F(cell.LogicFirstP90Ms),
                    F(cell.LogicFirstP95Ms), F(cell.LegacyP50Ms),
                    F(cell.LegacyP90Ms), F(cell.LegacyP95Ms),
                    F(cell.LogicFirstMeanMs), F(cell.LegacyMeanMs),
                    cell.DistinctLogicFirstSignatures,
                    cell.BlueprintAttempts, cell.CatPlacementAttempts,
                    cell.RegionCompletionAttempts, cell.RepairAttempts,
                    cell.LowerTierLeaks, cell.StructuralFailures,
                    cell.NotUniqueFailures, cell.TooEasyFailures,
                    cell.TooHardFailures, cell.StalledFailures));
            return string.Join("\n", lines);
        }

        private static LogicFirstBenchmarkCell RunCell(
            int size,
            DifficultyRank tier,
            int requested,
            int baseSeed)
        {
            var logicTimes = new List<double>();
            var legacyTimes = new List<double>();
            var signatures = new HashSet<string>();
            var logicAccepted = 0;
            var legacyAccepted = 0;
            var blueprints = 0;
            var repairs = 0;
            var leaks = 0;
            var catPlacements = 0;
            var completions = 0;
            var structural = 0;
            var notUnique = 0;
            var tooEasy = 0;
            var tooHard = 0;
            var stalled = 0;
            var limits = new SolverLimits(1000000, size);
            var budgets = new GenerationSolverBudgets(
                limits, limits, limits,
                new HumanSolverBudgetProfile(
                    1000000, 1000000, 1000000, 2048, 2));
            for (var sample = 0; sample < requested; sample++)
            {
                var seed = DeterministicRandom.DeriveSeed(baseSeed,
                    size * 10000 + (int)tier * 100 + sample);
                var stopwatch = Stopwatch.StartNew();
                var search = new LogicFirstGenerationSearch(
                    size, tier, seed, LogicFirstSearchBudget.Default(size),
                    budgets, 0.35f, 0.20f, signatures);
                while (!search.IsFinished) search.Step(16);
                stopwatch.Stop();
                logicTimes.Add(stopwatch.Elapsed.TotalMilliseconds);
                blueprints += search.Statistics.BlueprintAttempts;
                catPlacements += search.Statistics.CatPlacementAttempts;
                completions += search.Statistics.RegionCompletionAttempts;
                repairs += search.Statistics.RepairAttempts;
                leaks += search.Statistics.LowerTierLeaks;
                structural += Failure(search,
                    LogicFirstFailureCode.StructuralInvalid);
                notUnique += Failure(search, LogicFirstFailureCode.NotUnique);
                tooEasy += Failure(search,
                    LogicFirstFailureCode.DifficultyTooEasy);
                tooHard += Failure(search,
                    LogicFirstFailureCode.DifficultyTooHard);
                stalled += Failure(search,
                    LogicFirstFailureCode.HumanRulesStalled);
                if (search.Result.Success)
                {
                    logicAccepted++;
                    signatures.Add(search.Result.Signature);
                }

                var request = new GenerationRequest(
                    tier, size, seed, sample, DifficultyMatchMode.Exact);
                stopwatch.Restart();
                var legacy = AutomaticLevelGenerator.Generate(
                    request, (RegionStrategy)(sample % 5),
                    SdkDifficultyTarget.Hard, budgets, 1, null, true,
                    0.35f, 2, 2, 0.20f);
                stopwatch.Stop();
                legacyTimes.Add(stopwatch.Elapsed.TotalMilliseconds);
                if (legacy.Success) legacyAccepted++;
            }
            return new LogicFirstBenchmarkCell(size, tier, requested,
                logicAccepted, legacyAccepted, logicTimes, legacyTimes,
                signatures.Count, blueprints, catPlacements, completions,
                repairs, leaks, structural, notUnique, tooEasy, tooHard,
                stalled);
        }

        private static int Failure(
            LogicFirstGenerationSearch search,
            LogicFirstFailureCode code) =>
            search.Statistics.Failures.TryGetValue(code, out var count)
                ? count
                : 0;

        private static string F(double value) =>
            value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
