using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum LogicFirstPlacementStatus
    {
        Running,
        Completed,
        BudgetExceeded,
        Invalid
    }

    public sealed class LogicFirstCatPlacementCandidate
    {
        private readonly CellPosition[] cats;
        public IReadOnlyList<CellPosition> Cats => cats;
        public int CompatibilityScore { get; }
        public string Signature { get; }

        public LogicFirstCatPlacementCandidate(
            IReadOnlyList<CellPosition> source,
            int score)
        {
            cats = source == null
                ? Array.Empty<CellPosition>()
                : source.ToArray();
            CompatibilityScore = score;
            Signature = string.Join(",", cats.Select(value => value.Col));
        }
    }

    public sealed class LogicFirstCatPlacementSearch
    {
        private readonly int size;
        private readonly LogicBlueprint blueprint;
        private readonly int maximumNodes;
        private readonly int maximumCandidates;
        private readonly int[][] orderedColumns;
        private readonly int[] selected;
        private readonly int[] nextChoice;
        private readonly bool[] usedColumns;
        private readonly List<LogicFirstCatPlacementCandidate> candidates =
            new();
        private int row;

        public LogicFirstPlacementStatus Status { get; private set; }
        public int NodesVisited { get; private set; }
        public IReadOnlyList<LogicFirstCatPlacementCandidate> Candidates =>
            candidates;

        public LogicFirstCatPlacementSearch(
            int boardSize,
            DifficultyRank target,
            LogicBlueprint sourceBlueprint,
            int seed,
            int nodeBudget,
            int candidateLimit)
        {
            size = boardSize;
            blueprint = sourceBlueprint;
            maximumNodes = nodeBudget;
            maximumCandidates = candidateLimit;
            selected = new int[Math.Max(0, size)];
            nextChoice = new int[Math.Max(0, size)];
            usedColumns = new bool[Math.Max(0, size)];
            for (var i = 0; i < selected.Length; i++) selected[i] = -1;
            if (size < 4 || blueprint == null ||
                blueprint.BoardSize != size || blueprint.TargetTier != target ||
                maximumNodes <= 0 || maximumCandidates <= 0 ||
                !LogicBlueprintValidator.Validate(blueprint, out _))
            {
                orderedColumns = Array.Empty<int[]>();
                Status = LogicFirstPlacementStatus.Invalid;
                return;
            }
            orderedColumns = new int[size][];
            for (var currentRow = 0; currentRow < size; currentRow++)
            {
                var rowSeed = DeterministicRandom.DeriveSeed(seed, currentRow);
                orderedColumns[currentRow] = Enumerable.Range(0, size)
                    .OrderByDescending(column => Compatibility(
                        currentRow, column))
                    .ThenBy(column => Math.Abs(
                        DeterministicRandom.DeriveSeed(
                            rowSeed, column)))
                    .ThenBy(column => column).ToArray();
            }
            Status = LogicFirstPlacementStatus.Running;
        }

        public void Step()
        {
            if (Status != LogicFirstPlacementStatus.Running) return;
            if (NodesVisited >= maximumNodes)
            {
                Finish(LogicFirstPlacementStatus.BudgetExceeded);
                return;
            }
            NodesVisited++;
            if (row == size)
            {
                var cats = Enumerable.Range(0, size)
                    .Select(value => new CellPosition(value, selected[value]))
                    .ToArray();
                candidates.Add(new LogicFirstCatPlacementCandidate(
                    cats, Score(cats)));
                Backtrack();
                if (candidates.Count >= maximumCandidates)
                    Finish(LogicFirstPlacementStatus.Completed);
                return;
            }

            while (nextChoice[row] < size)
            {
                var column = orderedColumns[row][nextChoice[row]++];
                if (usedColumns[column]) continue;
                if (row > 0 && Math.Abs(selected[row - 1] - column) <= 1)
                    continue;
                selected[row] = column;
                usedColumns[column] = true;
                row++;
                if (row < size) nextChoice[row] = 0;
                return;
            }
            if (row == 0)
            {
                Finish(LogicFirstPlacementStatus.Completed);
                return;
            }
            Backtrack();
        }

        private void Backtrack()
        {
            if (row <= 0)
            {
                row = 0;
                return;
            }
            row--;
            var column = selected[row];
            if (column >= 0) usedColumns[column] = false;
            selected[row] = -1;
        }

        private void Finish(LogicFirstPlacementStatus status)
        {
            candidates.Sort((left, right) =>
            {
                var score = right.CompatibilityScore.CompareTo(
                    left.CompatibilityScore);
                return score != 0
                    ? score
                    : string.CompareOrdinal(left.Signature, right.Signature);
            });
            Status = status;
        }

        private int Score(IReadOnlyList<CellPosition> cats)
        {
            var value = 0;
            for (var rowIndex = 0; rowIndex < cats.Count; rowIndex++)
                value += Compatibility(rowIndex, cats[rowIndex].Col);
            return value;
        }

        private int Compatibility(int currentRow, int column)
        {
            var score = 0;
            for (var i = 0; i < blueprint.CatRequirements.Count; i++)
            {
                var requirement = blueprint.CatRequirements[i];
                if (requirement.Row != currentRow) continue;
                var distance = Math.Abs(
                    requirement.PreferredColumn - column);
                score += requirement.Required && distance == 0
                    ? 10000
                    : Math.Max(0, 1000 - distance * 200);
                if (column < requirement.MinimumDistanceFromEdge ||
                    column >= size - requirement.MinimumDistanceFromEdge)
                    score -= 1000;
            }
            for (var i = 0; i < blueprint.Anchors.Count; i++)
            {
                var anchor = blueprint.Anchors[i];
                if (anchor.Role != LogicAnchorRole.CatSeed ||
                    anchor.Cell.Row != currentRow) continue;
                score += Math.Max(0, 600 -
                    Math.Abs(anchor.Cell.Col - column) * 150);
            }
            return score;
        }
    }
}
