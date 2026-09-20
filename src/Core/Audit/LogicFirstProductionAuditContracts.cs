using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Meowdoku.Generation.Audit
{
    [Serializable]
    public sealed class LogicFirstAuditProvenance
    {
        public string Timestamp;
        public string AuditRunId;
        public string GitCommit;
        public string SourceSnapshotHash;
        public string GeneratorVersion;
        public int HumanProfileVersion;
        public int BenchmarkSchemaVersion;
        public string BlueprintLibraryVersion;
        public string ExactSolverVersion;
        public string RegionLogicAnalyzerVersion;
        public string SeedCorpusHash;
        public int BaseSeed;
        public string BoardRange;
        public string Targets;
        public string Budgets;
        public string FeatureFlags;
    }

    [Serializable]
    public sealed class LogicFirstAuditRecord
    {
        public string AuditRunId;
        public string GeneratorVersion;
        public string GitCommit;
        public string SourceSnapshotHash;
        public int LevelIndex;
        public int BoardSize;
        public string TargetDifficulty;
        public string ActualDifficulty;
        public int BaseSeed;
        public int LevelSeed;
        public string BlueprintId;
        public string BlueprintVariant;
        public string CatPlacementSignature;
        public string RegionSignature;
        public string FullLevelSignature;
        public string CanonicalRegionSignature;
        public bool StructuralValid;
        public string ExactSolutionCount;
        public string UniqueStatus;
        public bool TargetSolutionMatchesExactSolution;
        public string HumanSolveStatus;
        public string HardestRequiredTechnique;
        public int MaximumAssumptionDepth;
        public int MaximumDependencyDepth;
        public int DependentAdvancedDeductionCount;
        public int CriticalChainLength;
        public int CrossAxisTransitionCount;
        public float ChainedReasoningScore;
        public string CriticalChainSignature;
        public int HumanStepCount;
        public bool LowerTierLeakDetected;
        public string R1Status;
        public string R2Status;
        public string R3Status;
        public string R4Status;
        public int RepairAttempts;
        public int GenerationAttempts;
        public int BlueprintAttempts;
        public int CatPlacementAttempts;
        public int RegionCompletionAttempts;
        public int FamilySwitches;
        public string FamilyAttemptSummary;
        public string FamilyDuplicateSummary;
        public string FamilyRejectionSummary;
        public double GenerationTimeMs;
        public bool ProductionAccepted;
        public bool Accepted;
        public string FailureReason;
        public string LogicTraceSignature;

        [NonSerialized] public GeneratedLevelData GeneratedData;
        [NonSerialized] public string ProductionSignature;

        public string DeterministicIdentity() => string.Join("|",
            BlueprintId, BlueprintVariant, CatPlacementSignature,
            RegionSignature, FullLevelSignature, CanonicalRegionSignature,
            ActualDifficulty, ExactSolutionCount, UniqueStatus,
            HumanSolveStatus, HardestRequiredTechnique,
            MaximumAssumptionDepth, MaximumDependencyDepth,
            DependentAdvancedDeductionCount, CriticalChainLength,
            CrossAxisTransitionCount, ChainedReasoningScore,
            CriticalChainSignature, HumanStepCount,
            LowerTierLeakDetected, R1Status, R2Status, R3Status, R4Status,
            FamilySwitches, FamilyAttemptSummary, FamilyDuplicateSummary,
            FamilyRejectionSummary,
            ProductionAccepted, Accepted, FailureReason,
            LogicTraceSignature);
    }

    [Serializable]
    public sealed class LogicFirstAuditRun
    {
        public LogicFirstAuditProvenance Provenance;
        public List<LogicFirstAuditRecord> Records = new();
    }

    [Serializable]
    public sealed class LogicFirstAuditCellSummary
    {
        public int BoardSize;
        public string Tier;
        public int Requested;
        public int Accepted;
        public int StructuralPass;
        public int UniquePass;
        public int ActualMatches;
        public int SolutionMatches;
        public int RawDistinct;
        public int CanonicalDistinct;
        public int CatDistinct;
        public int BlueprintDistinct;
        public int TraceDistinct;
        public double AverageMs;
        public double P50Ms;
        public double P90Ms;
        public double P95Ms;
        public double MaximumMs;
        public int BlueprintAttempts;
        public int CatPlacementAttempts;
        public int RegionCompletionAttempts;
        public int RepairAttempts;
    }

    [Serializable]
    public sealed class LogicFirstAuditSummary
    {
        public LogicFirstAuditProvenance Provenance;
        public int Requested;
        public int Accepted;
        public int StructuralPass;
        public int UniquePass;
        public int ActualMatches;
        public int SolutionMatches;
        public int RawDistinct;
        public int CanonicalDistinct;
        public int CatDistinct;
        public int BlueprintDistinct;
        public int TraceDistinct;
        public int DeterminismMismatches;
        public int StressFixturesPassed;
        public int StressFixturesRequested;
        public int RoundTripsPassed;
        public int RoundTripsRequested;
        public bool RuntimeCompatible;
        public bool HumanPurityPassed;
        public string HumanPurityDetail;
        public string G1;
        public string G2;
        public string G3;
        public string G4;
        public string G5;
        public string G6;
        public string G7;
        public string G8;
        public string Conclusion;
        public List<string> Findings = new();
        public List<string> FailureDistribution = new();
        public List<LogicFirstAuditCellSummary> Cells = new();
    }

    public static class LogicFirstAuditSignatures
    {
        public static string Cats(
            int size,
            IReadOnlyList<CellPosition> cats) => Hash(string.Join(";",
            (cats ?? Array.Empty<CellPosition>())
            .OrderBy(value => value.Row).ThenBy(value => value.Col)
            .Select(value => $"{value.Row},{value.Col}")));

        public static string Regions(IReadOnlyList<int> regions) =>
            Hash(string.Join(",", regions ?? Array.Empty<int>()));

        public static string Full(
            int size,
            IReadOnlyList<int> regions,
            IReadOnlyList<CellPosition> cats) =>
            Hash(size + "|" + Regions(regions) + "|" + Cats(size, cats));

        public static string Canonical(
            int size,
            IReadOnlyList<int> regions,
            IReadOnlyList<CellPosition> cats)
        {
            if (size <= 0 || regions == null ||
                regions.Count != size * size || cats == null)
                return "NotSupported";
            string best = null;
            for (var transform = 0; transform < 8; transform++)
            {
                var transformedRegions = new int[size * size];
                var transformedCats = new List<CellPosition>(cats.Count);
                for (var row = 0; row < size; row++)
                for (var col = 0; col < size; col++)
                {
                    Transform(row, col, size, transform,
                        out var targetRow, out var targetCol);
                    transformedRegions[targetRow * size + targetCol] =
                        regions[row * size + col];
                }
                foreach (var cat in cats)
                {
                    Transform(cat.Row, cat.Col, size, transform,
                        out var row, out var col);
                    transformedCats.Add(new CellPosition(row, col));
                }
                NormalizeRegionIds(transformedRegions);
                var value = string.Join(",", transformedRegions) + "|" +
                    string.Join(";", transformedCats
                        .OrderBy(cat => cat.Row).ThenBy(cat => cat.Col)
                        .Select(cat => $"{cat.Row},{cat.Col}"));
                if (best == null || string.CompareOrdinal(value, best) < 0)
                    best = value;
            }
            return Hash(best ?? string.Empty);
        }

        public static string Trace(IReadOnlyList<HumanSolveStep> trace)
        {
            if (trace == null) return "NotSupported";
            return Hash(string.Join(";", trace.Select(step =>
                $"{step.Rule}:{step.RuleTier}:{step.AssumptionDepth}:" +
                $"{(step.IsPlacement ? 1 : 0)}:" +
                $"{Math.Sign(step.OpenCandidatesAfter - step.OpenCandidatesBefore)}")));
        }

        public static string Hash(string value)
        {
            using var sha = SHA256.Create();
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? ""));
            return BitConverter.ToString(bytes).Replace("-", "")
                .ToLowerInvariant();
        }

        private static void NormalizeRegionIds(int[] values)
        {
            var map = new Dictionary<int, int>();
            var next = 0;
            for (var i = 0; i < values.Length; i++)
            {
                if (!map.TryGetValue(values[i], out var normalized))
                {
                    normalized = next++;
                    map.Add(values[i], normalized);
                }
                values[i] = normalized;
            }
        }

        private static void Transform(
            int row,
            int col,
            int size,
            int transform,
            out int targetRow,
            out int targetCol)
        {
            switch (transform)
            {
                case 1: targetRow = col; targetCol = size - 1 - row; break;
                case 2: targetRow = size - 1 - row; targetCol = size - 1 - col; break;
                case 3: targetRow = size - 1 - col; targetCol = row; break;
                case 4: targetRow = row; targetCol = size - 1 - col; break;
                case 5: targetRow = size - 1 - row; targetCol = col; break;
                case 6: targetRow = col; targetCol = row; break;
                case 7: targetRow = size - 1 - col; targetCol = size - 1 - row; break;
                default: targetRow = row; targetCol = col; break;
            }
        }
    }
}
