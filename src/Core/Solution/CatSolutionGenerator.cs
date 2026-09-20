using System;
using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public enum SolutionGenerationStatus { Success, InvalidRequest, LimitReached }

    public sealed class CatSolutionGenerationResult
    {
        public SolutionGenerationStatus Status { get; }
        public IReadOnlyList<CellPosition> SolutionCats { get; }
        public int NodesVisited { get; }

        public CatSolutionGenerationResult(SolutionGenerationStatus status, IReadOnlyList<CellPosition> solutionCats, int nodesVisited)
        {
            Status = status;
            SolutionCats = solutionCats ?? Array.Empty<CellPosition>();
            NodesVisited = nodesVisited;
        }
    }

    public static class CatSolutionGenerator
    {
        public static CatSolutionGenerationResult Generate(int boardSize, int seed, SolverLimits limits)
        {
            if (boardSize < 1 || !limits.IsValid || limits.maxDepth < boardSize)
                return new CatSolutionGenerationResult(SolutionGenerationStatus.InvalidRequest, null, 0);

            var columns = new int[boardSize];
            var usedColumns = new bool[boardSize];
            var random = new DeterministicRandom(seed);
            var nodes = 0;
            if (!Search(0, boardSize, columns, usedColumns, random, limits, ref nodes))
                return new CatSolutionGenerationResult(SolutionGenerationStatus.LimitReached, null, nodes);

            var cats = new CellPosition[boardSize];
            for (var row = 0; row < boardSize; row++) cats[row] = new CellPosition(row, columns[row]);
            return new CatSolutionGenerationResult(SolutionGenerationStatus.Success, cats, nodes);
        }

        private static bool Search(int row, int size, int[] columns, bool[] used, DeterministicRandom random, SolverLimits limits, ref int nodes)
        {
            if (row == size) return true;
            var candidates = new List<int>();
            for (var col = 0; col < size; col++) if (!used[col] && (row == 0 || Math.Abs(columns[row - 1] - col) > 1)) candidates.Add(col);
            Shuffle(candidates, random);
            foreach (var col in candidates)
            {
                if (++nodes > limits.maxNodes) return false;
                columns[row] = col;
                used[col] = true;
                if (Search(row + 1, size, columns, used, random, limits, ref nodes)) return true;
                used[col] = false;
            }
            return false;
        }

        private static void Shuffle(List<int> values, DeterministicRandom random)
        {
            for (var i = values.Count - 1; i > 0; i--)
            {
                var j = random.Next(0, i + 1);
                (values[i], values[j]) = (values[j], values[i]);
            }
        }
    }
}
