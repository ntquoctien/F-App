using System;
using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public enum SdkDifficultyTarget
    {
        Easy,
        Hard,
        SuperHard
    }

    public enum CalibrationStatus
    {
        Uncalibrated,
        Provisional,
        Calibrated
    }

    [Serializable]
    public struct SolverLimits
    {
        public int maxNodes;
        public int maxDepth;

        public SolverLimits(int maxNodes, int maxDepth)
        {
            this.maxNodes = maxNodes;
            this.maxDepth = maxDepth;
        }

        public bool IsValid => maxNodes > 0 && maxDepth > 0;
    }

    [Serializable]
    public readonly struct GenerationSolverBudgets
    {
        public SolverLimits Solution { get; }
        public SolverLimits Unique { get; }
        public SolverLimits Human { get; }
        public HumanSolverBudgetProfile HumanProfile { get; }

        public GenerationSolverBudgets(
            SolverLimits solution,
            SolverLimits unique,
            SolverLimits human)
        {
            Solution = solution;
            Unique = unique;
            Human = human;
            HumanProfile = HumanSolverBudgetProfile.FromLegacy(
                human, DifficultyRank.R5);
        }

        public GenerationSolverBudgets(
            SolverLimits solution,
            SolverLimits unique,
            SolverLimits human,
            HumanSolverBudgetProfile humanProfile)
        {
            Solution = solution;
            Unique = unique;
            Human = human;
            HumanProfile = humanProfile;
        }

        public bool IsValid =>
            Solution.IsValid && Unique.IsValid && Human.IsValid &&
            HumanProfile.IsValid;

        public static GenerationSolverBudgets FromSingle(SolverLimits limits) =>
            new(limits, limits, limits);
    }

    [Serializable]
    public sealed class GenerationTierProfile
    {
        public DifficultyRank difficultyRank;
        public SdkDifficultyTarget sdkDifficultyTarget;
        public int timerSeconds;
        public CalibrationStatus calibrationStatus;
        public SolverLimits solverLimits;

        public DifficultyRank DifficultyRank => difficultyRank;
        public SdkDifficultyTarget SdkDifficultyTarget => sdkDifficultyTarget;
        public int TimerSeconds => timerSeconds;
        public CalibrationStatus CalibrationStatus => calibrationStatus;
        public SolverLimits SolverLimits => solverLimits;

        public GenerationTierProfile(
            DifficultyRank difficultyRank,
            SdkDifficultyTarget sdkDifficultyTarget,
            int timerSeconds,
            CalibrationStatus calibrationStatus,
            SolverLimits solverLimits)
        {
            this.difficultyRank = difficultyRank;
            this.sdkDifficultyTarget = sdkDifficultyTarget;
            this.timerSeconds = timerSeconds;
            this.calibrationStatus = calibrationStatus;
            this.solverLimits = solverLimits;
        }

        public bool HasExplicitTimer => timerSeconds > 0;
        public bool IsValid => HasExplicitTimer && solverLimits.IsValid;
    }

    public sealed class GeneratedLevelData
    {
        private readonly int[] regionIds;
        private readonly CellPosition[] solutionCats;
        private readonly CellPosition[] initialCats;

        public BoardDimensions BoardSize { get; }
        // Compatibility alias: the level definition stores ActualDifficulty.
        public DifficultyRank DifficultyRank { get; }
        public DifficultyRank ActualDifficulty => DifficultyRank;
        public DifficultyRank TargetDifficulty { get; }
        public DifficultyMatchMode DifficultyMatchMode { get; }
        public DifficultyRank MinimumDifficulty { get; }
        public DifficultyRank MaximumDifficulty { get; }
        public int LevelIndex { get; }
        public int EvaluationProfileVersion { get; }
        public SdkDifficultyTarget SdkDifficultyTarget { get; }
        public int Seed { get; }
        public IReadOnlyList<int> RegionIds => regionIds;
        public IReadOnlyList<CellPosition> SolutionCats => solutionCats;
        public IReadOnlyList<CellPosition> InitialCats => initialCats;

        public GeneratedLevelData(
            BoardDimensions boardSize,
            IEnumerable<int> regionIds,
            IEnumerable<CellPosition> solutionCats,
            DifficultyRank difficultyRank,
            SdkDifficultyTarget sdkDifficultyTarget,
            int seed,
            DifficultyRank? targetDifficulty = null,
            DifficultyMatchMode difficultyMatchMode =
                DifficultyMatchMode.Exact,
            DifficultyRank minimumDifficulty = DifficultyRank.R1,
            DifficultyRank maximumDifficulty = DifficultyRank.R5,
            int levelIndex = 0,
            int evaluationProfileVersion =
                HumanDifficultyEvaluationProfile.CurrentVersion,
            IEnumerable<CellPosition> initialCats = null)
        {
            if (regionIds == null) throw new ArgumentNullException(nameof(regionIds));
            if (solutionCats == null) throw new ArgumentNullException(nameof(solutionCats));

            BoardSize = boardSize;
            this.regionIds = Copy(regionIds);
            this.solutionCats = Copy(solutionCats);
            this.initialCats = initialCats == null
                ? System.Array.Empty<CellPosition>()
                : Copy(initialCats);
            DifficultyRank = difficultyRank;
            TargetDifficulty = targetDifficulty ?? difficultyRank;
            DifficultyMatchMode = difficultyMatchMode;
            MinimumDifficulty = minimumDifficulty;
            MaximumDifficulty = maximumDifficulty;
            LevelIndex = levelIndex;
            EvaluationProfileVersion = evaluationProfileVersion;
            SdkDifficultyTarget = sdkDifficultyTarget;
            Seed = seed;
        }

        public int[] CopyRegionIds() => (int[])regionIds.Clone();
        public CellPosition[] CopySolutionCats() => (CellPosition[])solutionCats.Clone();
        public CellPosition[] CopyInitialCats() => (CellPosition[])initialCats.Clone();

        private static int[] Copy(IEnumerable<int> values)
        {
            return values is int[] array ? (int[])array.Clone() : new List<int>(values).ToArray();
        }

        private static CellPosition[] Copy(IEnumerable<CellPosition> values)
        {
            return values is CellPosition[] array ? (CellPosition[])array.Clone() : new List<CellPosition>(values).ToArray();
        }
    }

    public sealed class GenerationRequest
    {
        public DifficultyRank DifficultyRank { get; }
        public DifficultyRank TargetDifficulty => DifficultyRank;
        public int BoardSize { get; }
        public int BaseSeed { get; }
        public int AttemptSalt { get; }
        public int LevelIndex { get; }
        public DifficultyMatchMode DifficultyMatchMode { get; }
        public DifficultyRank MinimumDifficulty { get; }
        public DifficultyRank MaximumDifficulty { get; }
        public bool IsValid =>
            BoardSize >= GenerationBoardSizeLimits.Minimum &&
            Enum.IsDefined(typeof(DifficultyRank), TargetDifficulty) &&
            Enum.IsDefined(
                typeof(DifficultyMatchMode),
                DifficultyMatchMode) &&
            (DifficultyMatchMode != DifficultyMatchMode.Range ||
             MinimumDifficulty <= MaximumDifficulty);

        public GenerationRequest(
            DifficultyRank targetDifficulty,
            int boardSize,
            int baseSeed,
            int attemptSalt,
            DifficultyMatchMode difficultyMatchMode =
                DifficultyMatchMode.Exact,
            DifficultyRank minimumDifficulty = DifficultyRank.R1,
            DifficultyRank maximumDifficulty = DifficultyRank.R5,
            int levelIndex = 0)
        {
            DifficultyRank = targetDifficulty;
            BoardSize = boardSize;
            BaseSeed = baseSeed;
            AttemptSalt = attemptSalt;
            DifficultyMatchMode = difficultyMatchMode;
            MinimumDifficulty = minimumDifficulty;
            MaximumDifficulty = maximumDifficulty;
            LevelIndex = levelIndex;
        }
    }
}
