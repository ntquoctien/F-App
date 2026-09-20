using System;
using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public enum GeneratorAlgorithmVersion
    {
        Unspecified = 0,
        LegacyShapeFirst = 1,
        DifficultyGuidedV2 = 2,
        LogicFirstV1 = 3
    }

    public enum LogicFirstFailureCode
    {
        None,
        InvalidRequest,
        NoCompatibleBlueprint,
        CatPlacementFailed,
        LogicCoreFailed,
        RegionCompletionFailed,
        StructuralInvalid,
        NoSolution,
        NotUnique,
        ExactSolverBudgetExceeded,
        HumanRulesStalled,
        HumanSolverBudgetExceeded,
        DifficultyTooEasy,
        DifficultyTooHard,
        LowerTierLeakUnrepairable,
        QualityBelowMinimum,
        Duplicate,
        SearchBudgetExhausted,
        InfrastructureFailure,
        Cancelled,
        R4DependencyChainInsufficient,
        TooManySingletonRegions,
        InitialForcedExposureTooHigh,
        RegionSizeImbalanceTooHigh,
        RegionTooLarge,
        RegionTooSmall,
        R4TopologyNotScalable,
        R4AssumptionDetected,
        R4OpeningTooForced,
        R4AdvancedChainTooWeak,
        R4OneBreakthroughCollapse,
        R4BlueprintDegenerated,
        R4LogicParticipationTooLow,
        R4TopologyQualityFailed
    }

    public enum LogicFirstSearchStage
    {
        Blueprint,
        CatPlacement,
        LogicCore,
        RegionCompletion,
        StructuralValidation,
        UniqueValidation,
        HumanEvaluation,
        LogicAnalysis,
        Repair,
        QualityValidation,
        DuplicateValidation,
        FinalValidation,
        Accepted,
        Exhausted,
        Cancelled,
        Invalid
    }

    public readonly struct LogicFirstSearchBudget
    {
        public int BlueprintAttempts { get; }
        public int CatPlacementsPerBlueprint { get; }
        public int LogicCoreAttemptsPerPlacement { get; }
        public int CompletionsPerCore { get; }
        public int CompletionDecisions { get; }
        public int RepairsPerCompletion { get; }
        public int MaximumOperations { get; }

        public LogicFirstSearchBudget(
            int blueprints,
            int placements,
            int cores,
            int completions,
            int completionDecisions,
            int repairs,
            int maximumOperations)
        {
            BlueprintAttempts = blueprints;
            CatPlacementsPerBlueprint = placements;
            LogicCoreAttemptsPerPlacement = cores;
            CompletionsPerCore = completions;
            CompletionDecisions = completionDecisions;
            RepairsPerCompletion = repairs;
            MaximumOperations = maximumOperations;
        }

        public bool IsValid =>
            BlueprintAttempts > 0 && CatPlacementsPerBlueprint > 0 &&
            LogicCoreAttemptsPerPlacement > 0 &&
            CompletionsPerCore > 0 && CompletionDecisions > 0 &&
            RepairsPerCompletion >= 0 && MaximumOperations > 0;

        public static LogicFirstSearchBudget Default(int size) => new(
            32, 12, 4, 6, Math.Max(256, size * size * 12), 5,
            Math.Max(4096, size * size * 8 * 12));
    }

    public sealed class ProtectedLogicCore
    {
        private readonly int[] owners;
        private readonly bool[] protectedCells;

        public int BoardSize { get; }
        public IReadOnlyList<int> Owners => owners;
        public IReadOnlyList<bool> ProtectedCells => protectedCells;

        public ProtectedLogicCore(
            int boardSize,
            IReadOnlyList<int> sourceOwners,
            IReadOnlyList<bool> sourceProtected)
        {
            BoardSize = boardSize;
            var count = Math.Max(0, boardSize * boardSize);
            owners = new int[count];
            protectedCells = new bool[count];
            for (var i = 0; i < count; i++)
            {
                owners[i] = sourceOwners != null && i < sourceOwners.Count
                    ? sourceOwners[i]
                    : -1;
                protectedCells[i] = sourceProtected != null &&
                                      i < sourceProtected.Count &&
                                      sourceProtected[i];
            }
        }

        public bool IsProtected(int cell) =>
            cell >= 0 && cell < protectedCells.Length &&
            protectedCells[cell];

        public bool AllowsOwner(int cell, int region) =>
            !IsProtected(cell) || owners[cell] == region;

        public int[] CopyOwners() => (int[])owners.Clone();
    }

    public sealed class LogicFirstAttemptStatistics
    {
        private readonly SortedDictionary<LogicFirstFailureCode, int>
            failures = new();
        private readonly SortedDictionary<string, int> familyAttempts =
            new(StringComparer.Ordinal);
        private readonly SortedDictionary<string, int> familyDuplicates =
            new(StringComparer.Ordinal);
        private readonly SortedDictionary<string, int> familyRejections =
            new(StringComparer.Ordinal);

        public int BlueprintAttempts { get; internal set; }
        public int CatPlacementAttempts { get; internal set; }
        public int LogicCoreAttempts { get; internal set; }
        public int RegionCompletionAttempts { get; internal set; }
        public int RepairAttempts { get; internal set; }
        public int CandidatesChecked { get; internal set; }
        public int UniqueFound { get; internal set; }
        public int WrongDifficulty { get; internal set; }
        public int LowerTierLeaks { get; internal set; }
        public int FamilySwitches { get; internal set; }
        public IReadOnlyDictionary<LogicFirstFailureCode, int> Failures =>
            failures;
        public IReadOnlyDictionary<string, int> FamilyAttempts =>
            familyAttempts;
        public IReadOnlyDictionary<string, int> FamilyDuplicates =>
            familyDuplicates;
        public IReadOnlyDictionary<string, int> FamilyRejections =>
            familyRejections;

        public void Record(LogicFirstFailureCode failure)
        {
            if (failure == LogicFirstFailureCode.None) return;
            failures.TryGetValue(failure, out var count);
            failures[failure] = count + 1;
        }

        internal void RecordFamilyAttempt(string familyId) =>
            Increment(familyAttempts, familyId);

        internal void RecordFamilyDuplicate(string familyId) =>
            Increment(familyDuplicates, familyId);

        internal void RecordFamilyRejection(
            string familyId,
            LogicFirstFailureCode failure) => Increment(
            familyRejections, familyId + ":" + failure);

        private static void Increment(
            IDictionary<string, int> values,
            string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            values.TryGetValue(key, out var count);
            values[key] = count + 1;
        }
    }

    public sealed class LogicFirstSearchProgress
    {
        public LogicFirstSearchStage Stage { get; internal set; }
        public int BlueprintAttempt { get; internal set; }
        public int CatPlacementAttempt { get; internal set; }
        public int LogicCoreAttempt { get; internal set; }
        public int RegionCompletionAttempt { get; internal set; }
        public int RepairAttempt { get; internal set; }
        public int Operations { get; internal set; }
        public string BlueprintId { get; internal set; } = string.Empty;
        public string FamilyId { get; internal set; } = string.Empty;
        public LogicFirstFailureCode LastFailure { get; internal set; }
        public bool IsPaused { get; internal set; }
    }

    public sealed class LogicFirstGenerationResult
    {
        public bool Success { get; }
        public GeneratedLevelData Data { get; }
        public HumanSolveResult HumanSolve { get; }
        public LevelEvaluation Evaluation { get; }
        public LogicFirstFailureCode Failure { get; }
        public string FailureDetail { get; }
        public string BlueprintId { get; }
        public string FamilyId { get; }
        public int FamilyVersion { get; }
        public string BlueprintLibraryVersion { get; }
        public string Signature { get; }
        public GeneratorAlgorithmVersion AlgorithmVersion { get; }
        public LogicFirstAttemptStatistics Statistics { get; }
        public R4ProductionAnalysis R4Analysis { get; }

        public LogicFirstGenerationResult(
            bool success,
            GeneratedLevelData data,
            HumanSolveResult humanSolve,
            LevelEvaluation evaluation,
            LogicFirstFailureCode failure,
            string failureDetail,
            string blueprintId,
            string signature,
            LogicFirstAttemptStatistics statistics,
            string familyId = null,
            int familyVersion = 0,
            R4ProductionAnalysis r4Analysis = null)
        {
            Success = success;
            Data = data;
            HumanSolve = humanSolve;
            Evaluation = evaluation;
            Failure = failure;
            FailureDetail = failureDetail ?? string.Empty;
            BlueprintId = blueprintId ?? string.Empty;
            FamilyId = familyId ?? string.Empty;
            FamilyVersion = familyVersion;
            BlueprintLibraryVersion =
                LogicBlueprintFamilyRegistry.LibraryVersion;
            Signature = signature ?? string.Empty;
            AlgorithmVersion = GeneratorAlgorithmVersion.LogicFirstV1;
            Statistics = statistics ?? new LogicFirstAttemptStatistics();
            R4Analysis = r4Analysis ?? R4ProductionAnalysis.NotEvaluated;
        }
    }
}
