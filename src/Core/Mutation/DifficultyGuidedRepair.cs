using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    /// <summary>
    /// Proposes one deterministic, trace-local boundary edit. It never judges
    /// difficulty or uniqueness; the normal candidate evaluator remains the
    /// authority for both gates.
    /// </summary>
    public static class DifficultyGuidedRepair
    {
        private readonly struct Move
        {
            public readonly int Cell;
            public readonly int TargetRegion;
            public readonly int Priority;
            public readonly int GuidanceScore;
            public readonly int Tie;
            public readonly int[] Regions;

            public Move(int cell, int targetRegion, int priority,
                int guidanceScore, int tie,
                int[] regions)
            {
                Cell = cell;
                TargetRegion = targetRegion;
                Priority = priority;
                GuidanceScore = guidanceScore;
                Tie = tie;
                Regions = regions;
            }
        }

        public static bool TryRepair(
            int size,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> targetSolution,
            HumanSolveResult solve,
            int seed,
            int repairOrdinal,
            out int[] repaired)
            => TryRepair(
                size, sourceRegions, targetSolution, solve, null,
                seed, repairOrdinal, out repaired);

        public static bool TryRepair(
            int size,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> targetSolution,
            HumanSolveResult solve,
            GenerationRequest request,
            int seed,
            int repairOrdinal,
            out int[] repaired)
        {
            repaired = null;
            if (size <= 0 || sourceRegions == null ||
                sourceRegions.Count != size * size || targetSolution == null ||
                targetSolution.Count != size || solve == null)
                return false;

            var protectedCells = new HashSet<int>(targetSolution.Select(
                cell => cell.Row * size + cell.Col));
            var increasing = request != null &&
                             solve.ActualDifficulty <
                             request.TargetDifficulty;
            var tracePriority = BuildTracePriority(
                size, solve.Trace, solve.DependencyAnalysis, increasing);
            var moves = new List<Move>();
            for (var cell = 0; cell < sourceRegions.Count; cell++)
            {
                if (protectedCells.Contains(cell)) continue;
                var row = cell / size;
                var column = cell % size;
                var targets = new HashSet<int>();
                Add(row - 1, column);
                Add(row + 1, column);
                Add(row, column - 1);
                Add(row, column + 1);
                foreach (var targetRegion in targets.OrderBy(value => value))
                {
                    var copy = sourceRegions.ToArray();
                    copy[cell] = targetRegion;
                    if (!RegionTopology.AreAllRegionsConnected(
                            size, copy, size) ||
                        !UniquenessGuidedRepair.IsSolutionValidForRegions(
                            size, copy, targetSolution))
                        continue;
                    moves.Add(new Move(
                        cell,
                        targetRegion,
                        tracePriority.TryGetValue(cell, out var priority)
                            ? priority
                            : int.MaxValue,
                        StructuralGuidanceScore(
                            size, copy, request, increasing),
                        DeterministicRandom.DeriveSeed(
                            seed, unchecked(cell * 397 ^ targetRegion * 31)),
                        copy));
                }

                void Add(int targetRow, int targetColumn)
                {
                    if (targetRow < 0 || targetRow >= size ||
                        targetColumn < 0 || targetColumn >= size)
                        return;
                    var region = sourceRegions[targetRow * size + targetColumn];
                    if (region != sourceRegions[cell]) targets.Add(region);
                }
            }

            if (moves.Count == 0) return false;
            var ordered = moves.OrderBy(move => move.Priority)
                .ThenByDescending(move => move.GuidanceScore)
                .ThenBy(move => move.Tie)
                .ThenBy(move => move.Cell)
                .ThenBy(move => move.TargetRegion)
                .ToArray();
            repaired = ordered[Math.Abs(repairOrdinal) % ordered.Length].Regions;
            return true;
        }

        public static bool IsCloserToTarget(
            HumanSolveResult before,
            HumanSolveResult after,
            GenerationRequest request)
        {
            if (before?.Status != HumanSolveStatus.Solved ||
                after?.Status != HumanSolveStatus.Solved || request == null)
                return false;
            return DifficultySearchProximityEvaluator.IsImprovement(
                before, after, request);
        }

        private static int Distance(
            DifficultyRank actual,
            GenerationRequest request)
        {
            var minimum = request.DifficultyMatchMode == DifficultyMatchMode.Range
                ? request.MinimumDifficulty
                : DifficultyRank.R1;
            var maximum = request.DifficultyMatchMode == DifficultyMatchMode.Range
                ? request.MaximumDifficulty
                : request.TargetDifficulty;
            if (request.DifficultyMatchMode == DifficultyMatchMode.Exact)
                minimum = maximum = request.TargetDifficulty;
            if (actual < minimum) return (int)minimum - (int)actual;
            if (actual > maximum) return (int)actual - (int)maximum;
            return 0;
        }

        private static DifficultyRank TargetCenter(GenerationRequest request) =>
            request.DifficultyMatchMode == DifficultyMatchMode.Range
                ? (DifficultyRank)(((int)request.MinimumDifficulty +
                                    (int)request.MaximumDifficulty) / 2)
                : request.TargetDifficulty;

        private static Dictionary<int, int> BuildTracePriority(
            int size,
            IReadOnlyList<HumanSolveStep> trace,
            ReasoningDependencyAnalysis dependency,
            bool increasing)
        {
            var result = new Dictionary<int, int>();
            if (trace == null) return result;
            var critical = new HashSet<int>(
                dependency?.CriticalStepIds ?? Array.Empty<int>());
            var ordered = increasing
                ? trace.OrderBy(step => critical.Contains(step.Index) ? 0 : 1)
                    .ThenByDescending(step =>
                        step.LogicalDependencyDepth)
                    .ThenBy(step => step.Index)
                : trace.OrderByDescending(step => step.Index);
            foreach (var step in ordered)
            {
                Add(step.Target);
                foreach (var cell in step.SourceCells) Add(cell);
                foreach (var cell in step.AffectedCells) Add(cell);
            }
            return result;

            void Add(CellPosition cell)
            {
                if (cell.Row < 0 || cell.Row >= size ||
                    cell.Col < 0 || cell.Col >= size)
                    return;
                var index = cell.Row * size + cell.Col;
                if (!result.ContainsKey(index)) result[index] = result.Count;
            }
        }

        private static int StructuralGuidanceScore(
            int size,
            IReadOnlyList<int> regions,
            GenerationRequest request,
            bool increasing)
        {
            if (request == null) return 0;
            var signals = DifficultyStructureEstimator.Evaluate(size, regions);
            var hardScore = signals.CrossAxisRegions * 50 +
                            signals.EstimatedDependencyUnits * 8 +
                            signals.BoundaryEdges * 2 -
                            signals.SingletonRegions * 100 -
                            signals.LineConfinedRegions * 40 -
                            (int)signals.RegionSizeVariance;
            return increasing ? hardScore : -hardScore;
        }
    }
}
