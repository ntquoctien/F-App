using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public enum GenerationFailureCode
    {
        None,
        InvalidRequest,
        SolutionFailed,
        RegionFailed,
        StructuralInvalid,
        NotUnique,
        SolutionMismatch,
        NotHumanSolvable,
        DifficultyMismatch,
        ExactDuplicate,
        QualityBelowMinimum,
        AttemptsExhausted,
        ExactSolverBudgetExceeded,
        HumanRulesStalled,
        HumanNodeBudgetExceeded,
        ContradictionBudgetExceeded,
        HumanInvalidState,
        HumanCycleDetected,
        HumanInternalError,
        DifficultyTooEasy,
        DifficultyTooHard,
        DifficultyOutOfRange,
        UnsolvedWithinSupportedRules,
        RegionShapeBelowMinimum,
        Duplicate,
        ExportFailed,

        // New values are appended to preserve serialized numeric values above.
        SolutionDuplicate,
        SolutionSearchExhausted,
        RegionSearchExhausted,
        MutationSearchExhausted,
        LevelGenerationExhausted,
        TargetSolutionLowPotential,
        ProbeExhausted,
        TooManySolutions,
        UniquenessRepairExhausted,
        DifficultyRepairExhausted,
        SearchOperationBudgetExceeded
    }

    public sealed class AutomaticGenerationResult
    {
        public bool Success { get; }
        public GeneratedLevelData Data { get; }
        public HumanSolveResult HumanSolve { get; }
        public int Attempts { get; }
        public GenerationFailureCode Failure { get; }
        public string Signature { get; }
        public LevelEvaluation Evaluation { get; }
        public GenerationAttemptStatistics Statistics { get; }
        public RegionStrategy Strategy { get; }
        public RegionGenerationAlgorithmVersion AlgorithmVersion { get; }

        public AutomaticGenerationResult(
            bool success,
            GeneratedLevelData data,
            HumanSolveResult humanSolve,
            int attempts,
            GenerationFailureCode failure,
            string signature,
            LevelEvaluation evaluation = null,
            GenerationAttemptStatistics statistics = null,
            RegionStrategy strategy = RegionStrategy.Balanced,
            RegionGenerationAlgorithmVersion algorithmVersion =
                RegionGenerationAlgorithmVersion.Legacy)
        {
            Success = success;
            Data = data;
            HumanSolve = humanSolve;
            Attempts = attempts;
            Failure = failure;
            Signature = signature ?? string.Empty;
            Evaluation = evaluation;
            Statistics = statistics ?? new GenerationAttemptStatistics();
            Strategy = strategy;
            AlgorithmVersion = algorithmVersion;
        }
    }

    public static class AutomaticLevelGenerator
    {
        public static AutomaticGenerationResult Generate(
            GenerationRequest request,
            RegionStrategy strategy,
            SdkDifficultyTarget sdkDifficulty,
            SolverLimits limits,
            int maxAttempts,
            ISet<string> existingSignatures = null,
            bool allowMutation = true,
            float minimumQualityScore = 0f,
            int maxRegionAttempts = 1,
            int maxMutationAttempts = 1,
            float minimumRegionShapeScore = 0f) =>
            Generate(
                request,
                strategy,
                sdkDifficulty,
                GenerationSolverBudgets.FromSingle(limits),
                maxAttempts,
                existingSignatures,
                allowMutation,
                minimumQualityScore,
                maxRegionAttempts,
                maxMutationAttempts,
                minimumRegionShapeScore);

        /// <summary>
        /// Compatibility synchronous wrapper. maxAttempts now has the precise
        /// meaning Solution Attempts / Level. Editor code should use
        /// CreateSearch and advance one Step per update.
        /// </summary>
        public static AutomaticGenerationResult Generate(
            GenerationRequest request,
            RegionStrategy strategy,
            SdkDifficultyTarget sdkDifficulty,
            GenerationSolverBudgets budgets,
            int maxAttempts,
            ISet<string> existingSignatures = null,
            bool allowMutation = true,
            float minimumQualityScore = 0f,
            int maxRegionAttempts = 1,
            int maxMutationAttempts = 1,
            float minimumRegionShapeScore = 0f)
        {
            var search = CreateSearch(
                request,
                strategy,
                null,
                sdkDifficulty,
                budgets,
                new GenerationSearchBudget(
                    maxAttempts,
                    maxRegionAttempts,
                    maxMutationAttempts),
                existingSignatures,
                allowMutation,
                minimumQualityScore,
                minimumRegionShapeScore);
            while (!search.IsComplete) search.Step();
            return search.Result;
        }

        public static LevelGenerationSearch CreateSearch(
            GenerationRequest request,
            RegionStrategy fallbackStrategy,
            IReadOnlyList<RegionStrategyWeight> strategyWeights,
            SdkDifficultyTarget sdkDifficulty,
            GenerationSolverBudgets budgets,
            GenerationSearchBudget searchBudget,
            ISet<string> existingSignatures = null,
            bool allowMutation = true,
            float minimumQualityScore = 0f,
            float minimumRegionShapeScore = 0f,
            IGenerationSearchHooks hooks = null,
            bool useLargeBoardTemplates = true) =>
            new(
                request,
                sdkDifficulty,
                budgets,
                searchBudget,
                fallbackStrategy,
                strategyWeights,
                existingSignatures,
                allowMutation,
                minimumQualityScore,
                minimumRegionShapeScore,
                hooks,
                useLargeBoardTemplates);
    }
}
