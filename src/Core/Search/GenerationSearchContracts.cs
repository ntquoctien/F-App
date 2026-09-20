using System;
using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public enum LevelSearchStage
    {
        GenerateSolution,
        GenerateRegion,
        EvaluateRegion,
        GenerateMutation,
        EvaluateMutation,
        Accepted,
        LevelGenerationExhausted,
        Invalid
    }

    public enum SolutionCountCategory
    {
        Unknown,
        Unique,
        Two,
        ThreeToFive,
        SixToTen,
        ElevenOrMore,
        SolverBudgetExceeded
    }

    [Serializable]
    public readonly struct GenerationSearchBudget
    {
        public int SolutionAttemptsPerLevel { get; }
        public int RegionAttemptsPerSolution { get; }
        public int MutationAttemptsPerRegion { get; }
        public int ProbeRegionsPerTargetSolution { get; }
        public int UniquenessRepairAttempts { get; }
        public int DifficultyRepairAttempts { get; }
        public int TopCandidatePoolSize { get; }
        public int ExactCountDiagnosticCap { get; }
        public int MaximumSearchOperations { get; }

        public GenerationSearchBudget(
            int solutionAttemptsPerLevel,
            int regionAttemptsPerSolution,
            int mutationAttemptsPerRegion)
        {
            SolutionAttemptsPerLevel = solutionAttemptsPerLevel;
            RegionAttemptsPerSolution = regionAttemptsPerSolution;
            MutationAttemptsPerRegion = mutationAttemptsPerRegion;
            ProbeRegionsPerTargetSolution = Math.Min(
                3, Math.Max(1, regionAttemptsPerSolution));
            UniquenessRepairAttempts = mutationAttemptsPerRegion;
            DifficultyRepairAttempts = mutationAttemptsPerRegion;
            TopCandidatePoolSize = 3;
            ExactCountDiagnosticCap = 64;
            MaximumSearchOperations = Math.Max(
                1,
                solutionAttemptsPerLevel *
                (2 + regionAttemptsPerSolution *
                    (2 + mutationAttemptsPerRegion * 2)) + 1);
        }

        public GenerationSearchBudget(
            int solutionAttemptsPerLevel,
            int probeRegionsPerTargetSolution,
            int regionAttemptsPerSolution,
            int uniquenessRepairAttempts,
            int difficultyRepairAttempts,
            int topCandidatePoolSize,
            int exactCountDiagnosticCap,
            int maximumSearchOperations)
        {
            SolutionAttemptsPerLevel = solutionAttemptsPerLevel;
            ProbeRegionsPerTargetSolution = probeRegionsPerTargetSolution;
            RegionAttemptsPerSolution = regionAttemptsPerSolution;
            UniquenessRepairAttempts = uniquenessRepairAttempts;
            DifficultyRepairAttempts = difficultyRepairAttempts;
            MutationAttemptsPerRegion = Math.Max(
                uniquenessRepairAttempts, difficultyRepairAttempts);
            TopCandidatePoolSize = topCandidatePoolSize;
            ExactCountDiagnosticCap = exactCountDiagnosticCap;
            MaximumSearchOperations = maximumSearchOperations;
        }

        public bool IsValid =>
            SolutionAttemptsPerLevel > 0 &&
            RegionAttemptsPerSolution > 0 &&
            ProbeRegionsPerTargetSolution > 0 &&
            ProbeRegionsPerTargetSolution <= RegionAttemptsPerSolution &&
            UniquenessRepairAttempts >= 0 &&
            DifficultyRepairAttempts >= 0 &&
            TopCandidatePoolSize > 0 && ExactCountDiagnosticCap >= 2 &&
            MaximumSearchOperations > 0;
    }

    public static class GenerationSeedHierarchy
    {
        private const int SolutionSalt = 0x534F4C;
        private const int MutationSalt = 0x4D5554;

        public static int LevelSeed(GenerationRequest request)
        {
            if (request == null) return 0;
            var levelKey = request.LevelIndex > 0
                ? request.LevelIndex
                : request.AttemptSalt;
            return DeterministicRandom.DeriveSeed(
                request.BaseSeed, levelKey * 1000);
        }

        public static int SolutionSeed(int levelSeed, int solutionAttempt) =>
            solutionAttempt == 0
                ? levelSeed
                : DeterministicRandom.DeriveSeed(
                    levelSeed ^ SolutionSalt, solutionAttempt);

        public static int RegionSeed(int solutionSeed, int regionAttempt) =>
            DeterministicRandom.DeriveSeed(
                solutionSeed, 31 + regionAttempt);

        public static int MutationSeed(int regionSeed, int mutationAttempt) =>
            DeterministicRandom.DeriveSeed(
                regionSeed ^ MutationSalt, mutationAttempt);
    }

    public sealed class GenerationCandidateEvaluation
    {
        public bool Accepted { get; }
        public GeneratedLevelData Data { get; }
        public HumanSolveResult HumanSolve { get; }
        public string Signature { get; }
        public LevelEvaluation Evaluation { get; }
        public GenerationFailureCode Failure { get; }
        public string Detail { get; }
        public SolutionCountResult ExactCount { get; }

        public GenerationCandidateEvaluation(
            bool accepted,
            GeneratedLevelData data,
            HumanSolveResult humanSolve,
            string signature,
            LevelEvaluation evaluation,
            GenerationFailureCode failure,
            string detail = null,
            SolutionCountResult exactCount = null)
        {
            Accepted = accepted;
            Data = data;
            HumanSolve = humanSolve;
            Signature = signature ?? string.Empty;
            Evaluation = evaluation;
            Failure = failure;
            Detail = detail ?? string.Empty;
            ExactCount = exactCount;
        }
    }

    public interface IGenerationSearchHooks
    {
        CatSolutionGenerationResult GenerateSolution(
            int boardSize,
            int seed,
            SolverLimits limits,
            int solutionAttempt);

        RegionGenerationResult GenerateRegion(
            int boardSize,
            IReadOnlyList<CellPosition> solutionCats,
            RegionStrategy strategy,
            int seed,
            int maxSteps,
            int solutionAttempt,
            int regionAttempt);

        bool TryMutate(
            int boardSize,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> solutionCats,
            int seed,
            int solutionAttempt,
            int regionAttempt,
            int mutationAttempt,
            out int[] mutated);

        GenerationCandidateEvaluation EvaluateCandidate(
            IReadOnlyList<int> regionIds,
            IReadOnlyList<CellPosition> solutionCats,
            int solutionSeed,
            RegionStrategy strategy);
    }

    public interface IConstructionDiagnosticsProvider
    {
        RegionConstructionDiagnostics LastConstructionDiagnostics { get; }
    }

    public interface IProductionOptimizationHooks :
        IConstructionDiagnosticsProvider
    {
        ProductionGenerationPolicyMode PolicyMode { get; }
        RegionGenerationAlgorithmVersion AlgorithmVersion { get; }
        DifficultyConstructionFeedback ConstructionFeedback { get; }
        CandidateOutcome LastCandidateOutcome { get; }
        RepairEligibility LastRepairEligibility { get; }
        RegionLogicAnalysis LastRegionLogicAnalysis { get; }
        bool RepairEligibilityEnabled { get; }

        void BeginSolution(int solutionAttempt);
        void ObserveCompletedCandidate(
            int boardSize,
            IReadOnlyList<int> regions,
            GenerationCandidateEvaluation evaluation,
            GenerationRequest request);
    }

    /// <summary>
    /// Optional target-guided extension. Production hooks implement this;
    /// legacy/custom hooks can continue using TryMutate unchanged.
    /// </summary>
    public interface ITargetGuidedSearchHooks : IGenerationSearchHooks
    {
        bool TryUniquenessRepair(
            int boardSize,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> targetSolution,
            SolutionCountResult exactCount,
            int seed,
            int repairOrdinal,
            out int[] repaired,
            out GuidedRepairEvidence evidence);

        bool TryDifficultyRepair(
            int boardSize,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> targetSolution,
            HumanSolveResult solve,
            GenerationRequest request,
            int seed,
            int repairOrdinal,
            out int[] repaired);
    }

    /// <summary>
    /// Phase 2 production extension. Keeping it separate preserves custom
    /// Phase 1 hooks and benchmark baselines that implement the legacy API.
    /// </summary>
    public interface ISolverGuidedSearchHooks : ITargetGuidedSearchHooks
    {
        bool TrySolverGuidedDifficultyRepair(
            int boardSize,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> targetSolution,
            HumanSolveResult solve,
            GenerationRequest request,
            int seed,
            int repairOrdinal,
            out SolverGuidedRepairPlan plan);
    }

    public sealed class LevelGenerationSearchProgress
    {
        public LevelSearchStage Stage { get; internal set; }
        public int SolutionAttempt { get; internal set; }
        public int RegionAttempt { get; internal set; }
        public int MutationAttempt { get; internal set; }
        public int MaximumSolutionAttempts { get; internal set; }
        public int MaximumRegionAttempts { get; internal set; }
        public int MaximumMutationAttempts { get; internal set; }
        public int TotalCandidates { get; internal set; }
        public RegionStrategy Strategy { get; internal set; }
        public GenerationFailureCode CurrentFailure { get; internal set; }
        public SolutionCountCategory SolutionCountCategory { get; internal set; }
        public RepairProgress LastRepairProgress { get; internal set; }
        public int DifficultyRepairAttempt { get; internal set; }
        public int ProbeAttempt { get; internal set; }
        public int MaximumProbeAttempts { get; internal set; }
        public int MaximumUniquenessRepairAttempts { get; internal set; }
        public int MaximumDifficultyRepairAttempts { get; internal set; }
        public int SearchOperations { get; internal set; }
        public string BestCandidate { get; internal set; } = string.Empty;
        public SolverGuidedRepairOutcome LastSolverGuidedRepair {
            get; internal set;
        }
        public RegionConstructionDiagnostics LastConstructionDiagnostics {
            get; internal set;
        }
        public RegionGenerationAlgorithmVersion AlgorithmVersion {
            get; internal set;
        }
        public ProductionGenerationPolicyMode ProductionPolicy {
            get; internal set;
        }
        public CandidateOutcome CandidateOutcome { get; internal set; }
        public RepairEligibility RepairEligibility { get; internal set; }
        public RegionLogicAnalysis LastRegionLogicAnalysis { get; internal set; }
    }
}
