using System;
using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public enum SolutionCountStatus { NoSolution, Unique, Multiple, LimitReached, InvalidInput }

    public sealed class SolutionCountResult
    {
        public SolutionCountStatus Status { get; }
        public int SolutionCount { get; }
        public int NodesVisited { get; }
        public IReadOnlyList<CellPosition> UniqueSolution { get; }
        public IReadOnlyList<CellPosition> FirstSolution { get; }
        public IReadOnlyList<CellPosition> SecondSolution { get; }
        public bool ReachedSolutionCap { get; }

        public SolutionCountResult(
            SolutionCountStatus status,
            int count,
            int nodes,
            IReadOnlyList<CellPosition> uniqueSolution,
            IReadOnlyList<CellPosition> firstSolution = null,
            IReadOnlyList<CellPosition> secondSolution = null,
            bool reachedSolutionCap = false)
        {
            Status = status;
            SolutionCount = count;
            NodesVisited = nodes;
            UniqueSolution = uniqueSolution ?? Array.Empty<CellPosition>();
            FirstSolution = firstSolution ?? Array.Empty<CellPosition>();
            SecondSolution = secondSolution ?? Array.Empty<CellPosition>();
            ReachedSolutionCap = reachedSolutionCap;
        }
    }

    public static class IndependentSolutionCounter
    {
        public static SolutionCountResult Count(int size, IReadOnlyList<int> regionIds, SolverLimits limits)
            => CountUpTo(size, regionIds, limits, 2);

        /// <summary>
        /// Diagnostic bounded count. Production uniqueness continues to call
        /// Count(), which stops at solution two. This API never performs an
        /// unbounded exhaustive count and does not consume intended cats.
        /// </summary>
        public static SolutionCountResult CountUpTo(
            int size,
            IReadOnlyList<int> regionIds,
            SolverLimits limits,
            int solutionCap)
        {
            if (size <= 0 || regionIds == null ||
                regionIds.Count != size * size || !limits.IsValid ||
                limits.maxDepth < size || solutionCap < 2)
                return new SolutionCountResult(SolutionCountStatus.InvalidInput, 0, 0, null);

            var normalizedRegions = new int[regionIds.Count];
            var sourceIds = new List<int>();
            for (var i = 0; i < regionIds.Count; i++)
            {
                if (regionIds[i] < 0)
                    return new SolutionCountResult(SolutionCountStatus.InvalidInput, 0, 0, null);
                var normalized = sourceIds.IndexOf(regionIds[i]);
                if (normalized < 0) { sourceIds.Add(regionIds[i]); normalized = sourceIds.Count - 1; }
                normalizedRegions[i] = normalized;
            }
            if (sourceIds.Count != size)
                return new SolutionCountResult(SolutionCountStatus.InvalidInput, 0, 0, null);

            var assignedColumns = new int[size];
            for (var i = 0; i < size; i++) assignedColumns[i] = -1;
            var usedColumns = new bool[size];
            var usedRegions = new bool[size];
            var nodes = 0;
            var count = 0;
            var limitReached = false;
            int[] firstSolution = null;
            int[] secondSolution = null;

            Search(0);
            // Once two concrete witnesses exist, multiplicity is already
            // proven exactly. Hitting the diagnostic counting budget after
            // that must not hide a valid NotUnique result.
            if (limitReached && count < 2)
                return new SolutionCountResult(
                    SolutionCountStatus.LimitReached,
                    count,
                    nodes,
                    null);
            if (count == 0) return new SolutionCountResult(SolutionCountStatus.NoSolution, 0, nodes, null);
            var firstCells = ToCells(firstSolution);
            var secondCells = ToCells(secondSolution);
            if (count > 1)
                return new SolutionCountResult(
                    SolutionCountStatus.Multiple,
                    count,
                    nodes,
                    null,
                    firstCells,
                    secondCells,
                    count >= solutionCap);

            return new SolutionCountResult(
                SolutionCountStatus.Unique,
                1,
                nodes,
                firstCells,
                firstCells);

            void Search(int depth)
            {
                if (limitReached || count >= solutionCap) return;
                if (depth == size)
                {
                    count++;
                    if (count == 1) firstSolution = (int[])assignedColumns.Clone();
                    else if (count == 2)
                        secondSolution = (int[])assignedColumns.Clone();
                    return;
                }

                var bestRow = -1;
                List<int> bestCandidates = null;
                for (var row = 0; row < size; row++)
                {
                    if (assignedColumns[row] >= 0) continue;
                    var candidates = BuildCandidates(row);
                    if (candidates.Count == 0) return;
                    if (bestCandidates == null || candidates.Count < bestCandidates.Count)
                    {
                        bestRow = row;
                        bestCandidates = candidates;
                        if (candidates.Count == 1) break;
                    }
                }

                foreach (var col in bestCandidates)
                {
                    if (++nodes > limits.maxNodes) { limitReached = true; return; }
                    var region = normalizedRegions[bestRow * size + col];
                    assignedColumns[bestRow] = col;
                    usedColumns[col] = true;
                    usedRegions[region] = true;
                    Search(depth + 1);
                    assignedColumns[bestRow] = -1;
                    usedColumns[col] = false;
                    usedRegions[region] = false;
                    if (limitReached || count >= solutionCap) return;
                }
            }

            CellPosition[] ToCells(int[] columns)
            {
                if (columns == null) return Array.Empty<CellPosition>();
                var cells = new CellPosition[size];
                for (var row = 0; row < size; row++)
                    cells[row] = new CellPosition(row, columns[row]);
                return cells;
            }

            List<int> BuildCandidates(int row)
            {
                var candidates = new List<int>();
                for (var col = 0; col < size; col++)
                {
                    var region = normalizedRegions[row * size + col];
                    if (usedColumns[col] || usedRegions[region]) continue;
                    var touches = false;
                    for (var otherRow = 0; otherRow < size; otherRow++)
                    {
                        var otherCol = assignedColumns[otherRow];
                        if (otherCol < 0) continue;
                        if (Math.Abs(otherRow - row) <= 1 && Math.Abs(otherCol - col) <= 1) { touches = true; break; }
                    }
                    if (!touches) candidates.Add(col);
                }
                return candidates;
            }
        }
    }
}
