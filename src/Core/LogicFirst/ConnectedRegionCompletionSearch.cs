using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum RegionCompletionStatus
    {
        Running,
        Completed,
        InvalidInput,
        NoCompletion,
        BudgetExceeded
    }

    public sealed class ConnectedRegionCompletionSearch
    {
        private readonly int size;
        private readonly int[] owners;
        private readonly int[] catAtCell;
        private readonly int maximumDecisions;
        private readonly int maximumRegionSize;
        private readonly Stack<Decision> decisions = new();
        private readonly int seed;

        public RegionCompletionStatus Status { get; private set; }
        public int DecisionsVisited { get; private set; }
        public int RollbackCount { get; private set; }
        public IReadOnlyList<int> RegionIds => owners;

        public ConnectedRegionCompletionSearch(
            ProtectedLogicCore core,
            IReadOnlyList<CellPosition> cats,
            int derivedSeed,
            int decisionBudget,
            int maximumRegionSizeDeviation = int.MaxValue)
        {
            seed = derivedSeed;
            maximumDecisions = decisionBudget;
            if (core == null || cats == null || core.BoardSize < 4 ||
                cats.Count != core.BoardSize || decisionBudget <= 0)
            {
                size = 0;
                owners = Array.Empty<int>();
                catAtCell = Array.Empty<int>();
                Status = RegionCompletionStatus.InvalidInput;
                return;
            }
            size = core.BoardSize;
            maximumRegionSize = maximumRegionSizeDeviation == int.MaxValue
                ? size * size
                : Math.Min(size * size,
                    size + Math.Max(0, maximumRegionSizeDeviation));
            owners = core.CopyOwners();
            catAtCell = Enumerable.Repeat(-1, size * size).ToArray();
            for (var region = 0; region < cats.Count; region++)
            {
                var cat = cats[region];
                if (cat.Row < 0 || cat.Row >= size || cat.Col < 0 ||
                    cat.Col >= size)
                {
                    Status = RegionCompletionStatus.InvalidInput;
                    return;
                }
                var cell = cat.Row * size + cat.Col;
                if (catAtCell[cell] >= 0 ||
                    (owners[cell] >= 0 && owners[cell] != region))
                {
                    Status = RegionCompletionStatus.InvalidInput;
                    return;
                }
                catAtCell[cell] = region;
                owners[cell] = region;
            }
            if (!SeedsAreConnected())
            {
                Status = RegionCompletionStatus.InvalidInput;
                return;
            }
            Status = RegionCompletionStatus.Running;
        }

        public void Step()
        {
            if (Status != RegionCompletionStatus.Running) return;
            if (DecisionsVisited >= maximumDecisions)
            {
                Status = RegionCompletionStatus.BudgetExceeded;
                return;
            }
            if (owners.All(value => value >= 0))
            {
                if (ValidateFinal())
                {
                    Status = RegionCompletionStatus.Completed;
                    return;
                }
                if (!Rollback()) Status = RegionCompletionStatus.NoCompletion;
                return;
            }

            if (decisions.Count > 0 && decisions.Peek().Cell >= 0 &&
                owners[decisions.Peek().Cell] < 0 &&
                decisions.Peek().NextOwner < decisions.Peek().Owners.Length)
            {
                TryNextOwner();
                return;
            }

            var choice = SelectCell();
            if (choice.Cell < 0 || choice.Owners.Length == 0)
            {
                if (!Rollback()) Status = RegionCompletionStatus.NoCompletion;
                return;
            }
            decisions.Push(choice);
            TryNextOwner();
        }

        private void TryNextOwner()
        {
            var decision = decisions.Pop();
            while (decision.NextOwner < decision.Owners.Length)
            {
                var owner = decision.Owners[decision.NextOwner++];
                DecisionsVisited++;
                owners[decision.Cell] = owner;
                decisions.Push(decision);
                if (ComponentsRemainViable()) return;
                decisions.Pop();
                owners[decision.Cell] = -1;
                RollbackCount++;
                if (DecisionsVisited >= maximumDecisions)
                {
                    Status = RegionCompletionStatus.BudgetExceeded;
                    return;
                }
            }
            owners[decision.Cell] = -1;
            if (!Rollback()) Status = RegionCompletionStatus.NoCompletion;
        }

        private bool Rollback()
        {
            while (decisions.Count > 0)
            {
                var previous = decisions.Pop();
                owners[previous.Cell] = -1;
                RollbackCount++;
                if (previous.NextOwner < previous.Owners.Length)
                {
                    decisions.Push(previous);
                    return true;
                }
            }
            return false;
        }

        private Decision SelectCell()
        {
            var bestCell = -1;
            int[] bestOwners = Array.Empty<int>();
            for (var cell = 0; cell < owners.Length; cell++)
            {
                if (owners[cell] >= 0) continue;
                var possible = AdjacentOwners(cell)
                    .Where(owner => catAtCell[cell] < 0 ||
                                    catAtCell[cell] == owner)
                    .Where(owner => RegionSize(owner) < maximumRegionSize)
                    .OrderBy(owner => RegionSize(owner))
                    .ThenBy(owner => Math.Abs(
                        DeterministicRandom.DeriveSeed(seed ^ cell, owner)))
                    .ThenBy(owner => owner).ToArray();
                if (possible.Length == 0) continue;
                if (bestCell < 0 || possible.Length < bestOwners.Length ||
                    possible.Length == bestOwners.Length && cell < bestCell)
                {
                    bestCell = cell;
                    bestOwners = possible;
                }
            }
            return new Decision(bestCell, bestOwners, 0);
        }

        private IEnumerable<int> AdjacentOwners(int cell)
        {
            var row = cell / size;
            var column = cell % size;
            var values = new SortedSet<int>();
            Add(row - 1, column, values);
            Add(row, column - 1, values);
            Add(row, column + 1, values);
            Add(row + 1, column, values);
            return values;
        }

        private void Add(int row, int column, ISet<int> values)
        {
            if (row < 0 || row >= size || column < 0 || column >= size) return;
            var owner = owners[row * size + column];
            if (owner >= 0) values.Add(owner);
        }

        private int RegionSize(int owner) => owners.Count(value => value == owner);

        private bool ComponentsRemainViable()
        {
            var visited = new bool[owners.Length];
            for (var start = 0; start < owners.Length; start++)
            {
                if (owners[start] >= 0 || visited[start]) continue;
                var queue = new Queue<int>();
                queue.Enqueue(start);
                visited[start] = true;
                var hasFrontier = false;
                while (queue.Count > 0)
                {
                    var cell = queue.Dequeue();
                    foreach (var neighbor in Neighbors(cell))
                    {
                        if (owners[neighbor] >= 0)
                        {
                            if (catAtCell[cell] < 0 ||
                                catAtCell[cell] == owners[neighbor])
                                hasFrontier = true;
                        }
                        else if (!visited[neighbor])
                        {
                            visited[neighbor] = true;
                            queue.Enqueue(neighbor);
                        }
                    }
                }
                if (!hasFrontier) return false;
            }
            return true;
        }

        private IEnumerable<int> Neighbors(int cell)
        {
            var row = cell / size;
            var column = cell % size;
            if (row > 0) yield return cell - size;
            if (column > 0) yield return cell - 1;
            if (column + 1 < size) yield return cell + 1;
            if (row + 1 < size) yield return cell + size;
        }

        private bool SeedsAreConnected()
        {
            for (var region = 0; region < size; region++)
            {
                var cells = Enumerable.Range(0, owners.Length)
                    .Where(cell => owners[cell] == region).ToArray();
                if (cells.Length == 0) return false;
                var reached = new HashSet<int> { cells[0] };
                var queue = new Queue<int>();
                queue.Enqueue(cells[0]);
                while (queue.Count > 0)
                    foreach (var next in Neighbors(queue.Dequeue()))
                        if (owners[next] == region && reached.Add(next))
                            queue.Enqueue(next);
                if (reached.Count != cells.Length) return false;
            }
            return true;
        }

        private bool ValidateFinal() =>
            owners.All(value => value >= 0 && value < size) &&
            Enumerable.Range(0, size).All(region =>
                RegionSize(region) <= maximumRegionSize) &&
            RegionTopology.AreAllRegionsConnected(size, owners, size) &&
            Enumerable.Range(0, size).All(region =>
                Enumerable.Range(0, catAtCell.Length).Count(cell =>
                    catAtCell[cell] == region && owners[cell] == region) == 1);

        private struct Decision
        {
            public int Cell;
            public int[] Owners;
            public int NextOwner;

            public Decision(int cell, int[] owners, int nextOwner)
            {
                Cell = cell;
                Owners = owners;
                NextOwner = nextOwner;
            }
        }
    }
}
