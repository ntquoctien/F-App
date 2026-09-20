using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Meowdoku.Generation
{
    public sealed class DifficultyObservabilityRecord
    {
        public const int CurrentSchemaVersion = 1;

        public string RecordId { get; }
        public string CanonicalLevelSignature { get; }
        public string CanonicalRegionSignature { get; }
        public int BoardSize { get; }
        public int BaseSeed { get; }
        public int LevelSeed { get; }
        public int SolutionSeed { get; }
        public int RegionSeed { get; }
        public int MutationSeed { get; }
        public int SolutionAttempt { get; }
        public int RegionAttempt { get; }
        public int MutationAttempt { get; }
        public string Strategy { get; }
        public DifficultyRank TargetDifficulty { get; }
        public DifficultyRank ProfileV2ActualDifficulty { get; }
        public int DifficultyProfileVersion { get; }
        public int MetricsSchemaVersion { get; }
        public SolutionCountStatus UniqueStatus { get; }
        public HumanSolveStatus HumanSolveStatus { get; }
        public int DeterministicNodeBudget { get; }
        public int ContradictionNodeBudget { get; }
        public int VisitedStateBudget { get; }
        public int AssumptionBranchBudget { get; }
        public int AssumptionDepthBudget { get; }
        public bool HumanComplexityAvailable { get; }
        public HumanSolverObservability Observability { get; }

        public DifficultyObservabilityRecord(
            string recordId,
            string canonicalLevelSignature,
            string canonicalRegionSignature,
            int boardSize,
            int baseSeed,
            int levelSeed,
            int solutionSeed,
            int regionSeed,
            int mutationSeed,
            int solutionAttempt,
            int regionAttempt,
            int mutationAttempt,
            string strategy,
            DifficultyRank targetDifficulty,
            DifficultyRank profileV2ActualDifficulty,
            HumanSolverBudgetProfile budget,
            SolutionCountStatus uniqueStatus,
            HumanSolveStatus humanSolveStatus,
            HumanSolverObservability observability)
        {
            RecordId = recordId ?? string.Empty;
            CanonicalLevelSignature = canonicalLevelSignature ?? string.Empty;
            CanonicalRegionSignature = canonicalRegionSignature ?? string.Empty;
            BoardSize = boardSize;
            BaseSeed = baseSeed;
            LevelSeed = levelSeed;
            SolutionSeed = solutionSeed;
            RegionSeed = regionSeed;
            MutationSeed = mutationSeed;
            SolutionAttempt = solutionAttempt;
            RegionAttempt = regionAttempt;
            MutationAttempt = mutationAttempt;
            Strategy = strategy ?? string.Empty;
            TargetDifficulty = targetDifficulty;
            ProfileV2ActualDifficulty = profileV2ActualDifficulty;
            DifficultyProfileVersion = HumanDifficultyEvaluationProfile.CurrentVersion;
            MetricsSchemaVersion = CurrentSchemaVersion;
            UniqueStatus = uniqueStatus;
            HumanSolveStatus = humanSolveStatus;
            DeterministicNodeBudget = budget.deterministicNodeBudget;
            ContradictionNodeBudget = budget.contradictionNodeBudget;
            VisitedStateBudget = budget.visitedStateBudget;
            AssumptionBranchBudget = budget.maxAssumptionBranches;
            AssumptionDepthBudget = budget.maxAssumptionDepth;
            Observability = observability;
            HumanComplexityAvailable = observability != null;
        }
    }

    public static class DifficultyObservabilitySerializer
    {
        private static readonly string[] CsvHeader =
        {
            "record_id", "level_signature", "region_signature",
            "board_size", "base_seed", "level_seed", "solution_seed",
            "region_seed", "mutation_seed", "solution_attempt",
            "region_attempt", "mutation_attempt", "strategy", "target_tier",
            "profile_v2_actual_tier", "profile_version", "metrics_schema_version",
            "unique_status", "human_status", "human_complexity_available",
            "deterministic_node_budget", "contradiction_node_budget",
            "visited_state_budget", "assumption_branch_budget",
            "assumption_depth_budget", "hardest_technique", "mainline_steps",
            "mainline_eliminations", "successful_assumptions",
            "maximum_successful_depth", "ambiguity_area_raw"
        };

        public static string ToCsv(
            IEnumerable<DifficultyObservabilityRecord> records)
        {
            var builder = new StringBuilder();
            builder.AppendLine(string.Join(",", CsvHeader));
            foreach (var record in Ordered(records))
            {
                var player = record.Observability?.PlayerMetrics;
                AppendCsvRow(builder, new[]
                {
                    record.RecordId, record.CanonicalLevelSignature,
                    record.CanonicalRegionSignature, I(record.BoardSize),
                    I(record.BaseSeed), I(record.LevelSeed), I(record.SolutionSeed),
                    I(record.RegionSeed), I(record.MutationSeed),
                    I(record.SolutionAttempt), I(record.RegionAttempt),
                    I(record.MutationAttempt), record.Strategy,
                    record.TargetDifficulty.ToString(),
                    record.ProfileV2ActualDifficulty.ToString(),
                    I(record.DifficultyProfileVersion), I(record.MetricsSchemaVersion),
                    record.UniqueStatus.ToString(), record.HumanSolveStatus.ToString(),
                    record.HumanComplexityAvailable ? "true" : "false",
                    I(record.DeterministicNodeBudget),
                    I(record.ContradictionNodeBudget), I(record.VisitedStateBudget),
                    I(record.AssumptionBranchBudget), I(record.AssumptionDepthBudget),
                    record.Observability?.HardestTechnique.ToString() ?? string.Empty,
                    player == null ? string.Empty : I(player.MainlineStepCount),
                    player == null ? string.Empty : I(player.MainlineCandidateEliminationCount),
                    player == null ? string.Empty : I(player.SuccessfulMainlineAssumptionCount),
                    player == null ? string.Empty : I(player.MaximumSuccessfulAssumptionDepth),
                    player == null ? string.Empty : player.AmbiguityAreaRaw.ToString(CultureInfo.InvariantCulture)
                });
            }
            return builder.ToString();
        }

        public static string ToJson(
            IEnumerable<DifficultyObservabilityRecord> records)
        {
            var builder = new StringBuilder();
            builder.Append("{\"metricsSchemaVersion\":1,\"calibrationStatus\":\"Uncalibrated\",\"records\":[");
            var ordered = Ordered(records).ToArray();
            for (var i = 0; i < ordered.Length; i++)
            {
                if (i > 0) builder.Append(',');
                AppendJsonRecord(builder, ordered[i]);
            }
            builder.Append("]}");
            return builder.ToString();
        }

        private static IEnumerable<DifficultyObservabilityRecord> Ordered(
            IEnumerable<DifficultyObservabilityRecord> records) =>
            (records ?? Array.Empty<DifficultyObservabilityRecord>())
            .OrderBy(record => record.RecordId, StringComparer.Ordinal)
            .ThenBy(record => record.LevelSeed)
            .ThenBy(record => record.SolutionAttempt)
            .ThenBy(record => record.RegionAttempt)
            .ThenBy(record => record.MutationAttempt);

        private static void AppendJsonRecord(
            StringBuilder builder,
            DifficultyObservabilityRecord record)
        {
            var observation = record.Observability;
            var player = observation?.PlayerMetrics;
            var search = observation?.SearchMetrics;
            builder.Append('{');
            J(builder, "recordId", record.RecordId, true);
            J(builder, "levelSignature", record.CanonicalLevelSignature);
            J(builder, "regionSignature", record.CanonicalRegionSignature);
            N(builder, "boardSize", record.BoardSize);
            N(builder, "profileVersion", record.DifficultyProfileVersion);
            N(builder, "metricsSchemaVersion", record.MetricsSchemaVersion);
            J(builder, "targetTier", record.TargetDifficulty.ToString());
            J(builder, "profileV2ActualTier", record.ProfileV2ActualDifficulty.ToString());
            J(builder, "uniqueStatus", record.UniqueStatus.ToString());
            J(builder, "humanStatus", record.HumanSolveStatus.ToString());
            B(builder, "humanComplexityAvailable", record.HumanComplexityAvailable);
            J(builder, "hardestTechnique", observation?.HardestTechnique.ToString() ?? string.Empty);
            builder.Append(",\"playerMetrics\":");
            if (player == null) builder.Append("null");
            else
            {
                builder.Append('{');
                N(builder, "mainlineSteps", player.MainlineStepCount, true);
                N(builder, "mainlineEliminations", player.MainlineCandidateEliminationCount);
                N(builder, "mainlineVisitedStates", player.MainlineVisitedStateCount);
                N(builder, "successfulAssumptions", player.SuccessfulMainlineAssumptionCount);
                N(builder, "supportingNestedAssumptions", player.SupportingNestedAssumptionCount);
                N(builder, "maximumAssumptionDepth", player.MaximumSuccessfulAssumptionDepth);
                N(builder, "ambiguityAreaRaw", player.AmbiguityAreaRaw);
                N(builder, "initialCandidateDenominator", player.InitialCandidateCount);
                N(builder, "mainlineStepDenominator", player.AmbiguityStepDenominator);
                builder.Append('}');
            }
            builder.Append(",\"searchMetrics\":");
            if (search == null) builder.Append("null");
            else
            {
                builder.Append('{');
                N(builder, "attemptedAssumptions", search.AttemptedAssumptionCount, true);
                N(builder, "exploredBranches", search.ExploredBranchCount);
                N(builder, "rejectedBranches", search.RejectedNonUsefulBranchCount);
                N(builder, "mainlineVisitedStates", search.MainlineVisitedStateCount);
                N(builder, "branchVisitedStates", search.BranchVisitedStateCount);
                builder.Append('}');
            }
            builder.Append(",\"contradictions\":[");
            var evidence = observation?.Contradictions ?? Array.Empty<ContradictionEvidence>();
            for (var i = 0; i < evidence.Count; i++)
            {
                if (i > 0) builder.Append(',');
                var item = evidence[i];
                builder.Append('{');
                N(builder, "row", item.AssumedCell.Row, true);
                N(builder, "column", item.AssumedCell.Col);
                N(builder, "depth", item.AssumptionDepth);
                J(builder, "kind", item.Kind.ToString());
                N(builder, "directProofLength", item.DirectDeterministicRuleApplications);
                N(builder, "nestedProofLength", item.NestedProofLength);
                N(builder, "totalProofLength", item.TotalProofLength);
                N(builder, "affectedUnits", item.AffectedUnitCount);
                N(builder, "candidatesAtStart", item.CandidatesAtBranchStart);
                builder.Append('}');
            }
            builder.Append("]}");
        }

        private static void AppendCsvRow(StringBuilder builder, IEnumerable<string> values) =>
            builder.AppendLine(string.Join(",", values.Select(Csv)));
        private static string Csv(string value) =>
            value != null && (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
                ? "\"" + value.Replace("\"", "\"\"") + "\""
                : value ?? string.Empty;
        private static string I(int value) => value.ToString(CultureInfo.InvariantCulture);
        private static void J(StringBuilder b, string name, string value, bool first = false)
        {
            if (!first) b.Append(',');
            b.Append('"').Append(name).Append("\":\"").Append(E(value)).Append('"');
        }
        private static void N(StringBuilder b, string name, long value, bool first = false)
        {
            if (!first) b.Append(',');
            b.Append('"').Append(name).Append("\":").Append(value.ToString(CultureInfo.InvariantCulture));
        }
        private static void B(StringBuilder b, string name, bool value)
        {
            b.Append(',').Append('"').Append(name).Append("\":").Append(value ? "true" : "false");
        }
        private static string E(string value) => (value ?? string.Empty)
            .Replace("\\", "\\\\").Replace("\"", "\\\"")
            .Replace("\r", "\\r").Replace("\n", "\\n");
    }
}
