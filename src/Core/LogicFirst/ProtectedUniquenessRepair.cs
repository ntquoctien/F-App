using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum ProtectedUniquenessRepairStatus
    {
        Unique,
        NoSolution,
        StillMultiple,
        ExactBudgetExceeded,
        ProtectedCoreBlocked,
        InvalidInput
    }

    public sealed class ProtectedUniquenessRepairResult
    {
        private readonly int[] regionIds;
        public ProtectedUniquenessRepairStatus Status { get; }
        public IReadOnlyList<int> RegionIds => regionIds;
        public SolutionCountResult ExactCount { get; }
        public GuidedRepairEvidence Evidence { get; }
        public int Attempts { get; }

        public ProtectedUniquenessRepairResult(
            ProtectedUniquenessRepairStatus status,
            IReadOnlyList<int> regions,
            SolutionCountResult exact,
            GuidedRepairEvidence evidence,
            int attempts)
        {
            Status = status;
            regionIds = regions?.ToArray() ?? Array.Empty<int>();
            ExactCount = exact;
            Evidence = evidence;
            Attempts = attempts;
        }
    }

    public static class ProtectedUniquenessRepair
    {
        public static ProtectedUniquenessRepairResult TryRepair(
            int size,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> targetCats,
            ProtectedLogicCore protectedCore,
            SolverLimits limits,
            int seed,
            int maximumAttempts)
        {
            if (size <= 0 || sourceRegions == null ||
                sourceRegions.Count != size * size || targetCats == null ||
                targetCats.Count != size || protectedCore == null ||
                protectedCore.BoardSize != size || maximumAttempts < 0)
                return Result(ProtectedUniquenessRepairStatus.InvalidInput,
                    sourceRegions, null, null, 0);

            var current = sourceRegions.ToArray();
            var exact = IndependentSolutionCounter.CountUpTo(
                size, current, limits, 64);
            if (exact.Status == SolutionCountStatus.Unique)
                return Result(ProtectedUniquenessRepairStatus.Unique,
                    current, exact, null, 0);
            if (exact.Status == SolutionCountStatus.NoSolution)
                return Result(ProtectedUniquenessRepairStatus.NoSolution,
                    current, exact, null, 0);
            if (exact.Status == SolutionCountStatus.LimitReached)
                return Result(
                    ProtectedUniquenessRepairStatus.ExactBudgetExceeded,
                    current, exact, null, 0);

            var blocked = false;
            for (var attempt = 0; attempt < maximumAttempts; attempt++)
            {
                if (!UniquenessGuidedRepair.TryRepair(
                        size, current, targetCats, exact.FirstSolution,
                        exact.SecondSolution, seed, attempt,
                        out var repaired, out var evidence))
                    continue;
                if (!PreservesCore(repaired, protectedCore))
                {
                    blocked = true;
                    continue;
                }
                var after = IndependentSolutionCounter.CountUpTo(
                    size, repaired, limits, 64);
                if (after.Status == SolutionCountStatus.LimitReached)
                    return Result(
                        ProtectedUniquenessRepairStatus.ExactBudgetExceeded,
                        current, after, evidence, attempt + 1);
                if (after.Status == SolutionCountStatus.NoSolution) continue;
                if (after.Status == SolutionCountStatus.Unique)
                    return Result(ProtectedUniquenessRepairStatus.Unique,
                        repaired, after, evidence, attempt + 1);
                if (UniquenessGuidedRepair.Classify(exact, after) is
                    RepairProgress.Improved or RepairProgress.UniqueReached)
                {
                    current = repaired;
                    exact = after;
                }
            }
            return Result(blocked
                    ? ProtectedUniquenessRepairStatus.ProtectedCoreBlocked
                    : ProtectedUniquenessRepairStatus.StillMultiple,
                current, exact, null, maximumAttempts);
        }

        private static bool PreservesCore(
            IReadOnlyList<int> regions,
            ProtectedLogicCore core)
        {
            for (var cell = 0; cell < regions.Count; cell++)
                if (core.IsProtected(cell) &&
                    !core.AllowsOwner(cell, regions[cell])) return false;
            return true;
        }

        private static ProtectedUniquenessRepairResult Result(
            ProtectedUniquenessRepairStatus status,
            IReadOnlyList<int> regions,
            SolutionCountResult exact,
            GuidedRepairEvidence evidence,
            int attempts) => new(status, regions, exact, evidence, attempts);
    }
}
