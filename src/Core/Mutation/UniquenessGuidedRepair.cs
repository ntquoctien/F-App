using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum RepairProgress
    {
        Invalid,
        Improved,
        Neutral,
        Worse,
        UniqueReached
    }

    public sealed class GuidedRepairEvidence
    {
        public int ChangedCell { get; }
        public int SourceRegion { get; }
        public int TargetRegion { get; }
        public int InvalidatedWitnessCount { get; }
        public SolutionDifferenceMask DifferenceMask { get; }

        public GuidedRepairEvidence(
            int changedCell,
            int sourceRegion,
            int targetRegion,
            int invalidatedWitnessCount,
            SolutionDifferenceMask differenceMask)
        {
            ChangedCell = changedCell;
            SourceRegion = sourceRegion;
            TargetRegion = targetRegion;
            InvalidatedWitnessCount = invalidatedWitnessCount;
            DifferenceMask = differenceMask;
        }
    }

    public static class UniquenessGuidedRepair
    {
        private readonly struct MoveCandidate
        {
            public readonly int Cell;
            public readonly int SourceRegion;
            public readonly int TargetRegion;
            public readonly int InvalidatedWitnessCount;
            public readonly int TieBreak;
            public readonly int[] Regions;

            public MoveCandidate(
                int cell,
                int sourceRegion,
                int targetRegion,
                int invalidatedWitnessCount,
                int tieBreak,
                int[] regions)
            {
                Cell = cell;
                SourceRegion = sourceRegion;
                TargetRegion = targetRegion;
                InvalidatedWitnessCount = invalidatedWitnessCount;
                TieBreak = tieBreak;
                Regions = regions;
            }
        }

        public static bool TryRepair(
            int size,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> targetSolution,
            IReadOnlyList<CellPosition> firstWitness,
            IReadOnlyList<CellPosition> secondWitness,
            int seed,
            out int[] repaired,
            out GuidedRepairEvidence evidence) =>
            TryRepair(
                size,
                sourceRegions,
                targetSolution,
                firstWitness,
                secondWitness,
                seed,
                0,
                out repaired,
                out evidence);

        public static bool TryRepair(
            int size,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> targetSolution,
            IReadOnlyList<CellPosition> firstWitness,
            IReadOnlyList<CellPosition> secondWitness,
            int seed,
            int repairOrdinal,
            out int[] repaired,
            out GuidedRepairEvidence evidence)
        {
            repaired = null;
            evidence = null;
            if (!IsValidInput(size, sourceRegions, targetSolution))
                return false;

            var witnesses = new[] { firstWitness, secondWitness }
                .Where(witness => witness != null && witness.Count == size)
                .ToArray();
            if (witnesses.Length == 0) return false;
            var mask = SolutionDifferenceMask.Build(
                size,
                targetSolution,
                firstWitness,
                secondWitness);
            if (mask.Cells.Count == 0) return false;

            var protectedCells = BuildProtectedCells(size, targetSolution);
            var candidates = new List<MoveCandidate>();
            for (var witnessIndex = 0;
                 witnessIndex < witnesses.Length;
                 witnessIndex++)
            {
                var witness = witnesses[witnessIndex];
                for (var i = 0; i < witness.Count; i++)
                {
                    var cat = witness[i];
                    var cell = cat.Row * size + cat.Col;
                    if (cell < 0 || cell >= sourceRegions.Count ||
                        protectedCells[cell])
                        continue;
                    var sourceRegion = sourceRegions[cell];
                    var neighborRegions = NeighborRegions(
                        size, sourceRegions, cell);
                    for (var neighborIndex = 0;
                         neighborIndex < neighborRegions.Count;
                         neighborIndex++)
                    {
                        var targetRegion = neighborRegions[neighborIndex];
                        var copy = sourceRegions.ToArray();
                        copy[cell] = targetRegion;
                        if (!RegionTopology.AreAllRegionsConnected(
                                size, copy, size) ||
                            !OwnsExactlyOneTargetCat(
                                size, copy, targetSolution))
                            continue;

                        var invalidated = 0;
                        for (var candidateWitness = 0;
                             candidateWitness < witnesses.Length;
                             candidateWitness++)
                            if (!IsSolutionValidForRegions(
                                    size,
                                    copy,
                                    witnesses[candidateWitness]))
                                invalidated++;
                        if (invalidated == 0) continue;

                        var tieBreak = DeterministicRandom.DeriveSeed(
                            seed,
                            unchecked(cell * 397 ^ targetRegion * 31));
                        candidates.Add(new MoveCandidate(
                            cell,
                            sourceRegion,
                            targetRegion,
                            invalidated,
                            tieBreak,
                            copy));
                    }
                }
            }

            if (candidates.Count == 0) return false;
            var ordered = candidates
                .OrderByDescending(candidate =>
                    candidate.InvalidatedWitnessCount)
                .ThenBy(candidate => candidate.TieBreak)
                .ThenBy(candidate => candidate.Cell)
                .ThenBy(candidate => candidate.TargetRegion)
                .ToArray();
            var chosen = ordered[Math.Abs(repairOrdinal) % ordered.Length];
            repaired = chosen.Regions;
            evidence = new GuidedRepairEvidence(
                chosen.Cell,
                chosen.SourceRegion,
                chosen.TargetRegion,
                chosen.InvalidatedWitnessCount,
                mask);
            return true;
        }

        public static RepairProgress Classify(
            SolutionCountResult before,
            SolutionCountResult after)
        {
            if (!TryGetBoundedCount(before, out var beforeCount) ||
                !TryGetBoundedCount(after, out var afterCount))
                return RepairProgress.Invalid;
            if (afterCount == 1 && beforeCount > 1)
                return RepairProgress.UniqueReached;
            if (afterCount < beforeCount) return RepairProgress.Improved;
            if (afterCount > beforeCount) return RepairProgress.Worse;
            return RepairProgress.Neutral;
        }

        public static bool IsSolutionValidForRegions(
            int size,
            IReadOnlyList<int> regions,
            IReadOnlyList<CellPosition> solution)
        {
            if (size <= 0 || regions == null ||
                regions.Count != size * size || solution == null ||
                solution.Count != size)
                return false;
            var rows = new HashSet<int>();
            var columns = new HashSet<int>();
            var ownedRegions = new HashSet<int>();
            for (var i = 0; i < solution.Count; i++)
            {
                var cat = solution[i];
                if (cat.Row < 0 || cat.Row >= size ||
                    cat.Col < 0 || cat.Col >= size ||
                    !rows.Add(cat.Row) || !columns.Add(cat.Col) ||
                    !ownedRegions.Add(regions[cat.Row * size + cat.Col]))
                    return false;
                for (var previous = 0; previous < i; previous++)
                    if (Math.Abs(solution[previous].Row - cat.Row) <= 1 &&
                        Math.Abs(solution[previous].Col - cat.Col) <= 1)
                        return false;
            }
            return ownedRegions.Count == size;
        }

        private static bool TryGetBoundedCount(
            SolutionCountResult result,
            out int count)
        {
            count = -1;
            if (result == null) return false;
            if (result.Status == SolutionCountStatus.Unique)
            {
                count = 1;
                return true;
            }
            if (result.Status != SolutionCountStatus.Multiple) return false;
            count = result.SolutionCount;
            return true;
        }

        private static bool IsValidInput(
            int size,
            IReadOnlyList<int> regions,
            IReadOnlyList<CellPosition> targetSolution) =>
            size > 0 && regions != null && regions.Count == size * size &&
            targetSolution != null && targetSolution.Count == size &&
            RegionTopology.AreAllRegionsConnected(size, regions, size) &&
            OwnsExactlyOneTargetCat(size, regions, targetSolution);

        private static bool[] BuildProtectedCells(
            int size,
            IReadOnlyList<CellPosition> targetSolution)
        {
            var result = new bool[size * size];
            for (var i = 0; i < targetSolution.Count; i++)
            {
                var cat = targetSolution[i];
                if (cat.Row >= 0 && cat.Row < size &&
                    cat.Col >= 0 && cat.Col < size)
                    result[cat.Row * size + cat.Col] = true;
            }
            return result;
        }

        private static bool OwnsExactlyOneTargetCat(
            int size,
            IReadOnlyList<int> regions,
            IReadOnlyList<CellPosition> targetSolution) =>
            IsSolutionValidForRegions(size, regions, targetSolution);

        private static List<int> NeighborRegions(
            int size,
            IReadOnlyList<int> regions,
            int cell)
        {
            var result = new List<int>();
            var row = cell / size;
            var col = cell % size;
            var current = regions[cell];
            Add(row - 1, col);
            Add(row + 1, col);
            Add(row, col - 1);
            Add(row, col + 1);
            return result;

            void Add(int targetRow, int targetColumn)
            {
                if (targetRow < 0 || targetRow >= size ||
                    targetColumn < 0 || targetColumn >= size)
                    return;
                var region = regions[targetRow * size + targetColumn];
                if (region != current && !result.Contains(region))
                    result.Add(region);
            }
        }
    }
}
