using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum LogicCoreBuildStatus
    {
        Completed,
        InvalidInput,
        ConflictingAnchor,
        DisconnectedSeed,
        ImpossibleRelation
    }

    public sealed class LogicCoreBuildResult
    {
        private readonly LogicCoreRelationEvidence[] evidence;
        public LogicCoreBuildStatus Status { get; }
        public ProtectedLogicCore Core { get; }
        public string Detail { get; }
        public IReadOnlyList<LogicCoreRelationEvidence> Evidence => evidence;
        public bool Success => Status == LogicCoreBuildStatus.Completed;

        public LogicCoreBuildResult(
            LogicCoreBuildStatus status,
            ProtectedLogicCore core,
            string detail,
            IEnumerable<LogicCoreRelationEvidence> relationEvidence = null)
        {
            Status = status;
            Core = core;
            Detail = detail ?? string.Empty;
            evidence = (relationEvidence ??
                        Array.Empty<LogicCoreRelationEvidence>())
                .OrderBy(value => value.RelationId, StringComparer.Ordinal)
                .ToArray();
        }
    }

    public readonly struct LogicCoreRelationEvidence
    {
        public string RelationId { get; }
        public LogicTechnique Technique { get; }
        public int LeftCell { get; }
        public int RightCell { get; }

        public LogicCoreRelationEvidence(
            string relationId,
            LogicTechnique technique,
            int leftCell,
            int rightCell)
        {
            RelationId = relationId ?? string.Empty;
            Technique = technique;
            LeftCell = leftCell;
            RightCell = rightCell;
        }
    }

    public static class LogicCoreBuilder
    {
        private static readonly int[] RowOffsets = { -1, 0, 0, 1 };
        private static readonly int[] ColumnOffsets = { 0, -1, 1, 0 };

        public static LogicCoreBuildResult Build(
            LogicBlueprint blueprint,
            IReadOnlyList<CellPosition> cats)
        {
            if (blueprint == null || cats == null)
                return Failure(LogicCoreBuildStatus.InvalidInput,
                    "Blueprint or cat placement is null.");
            if (!LogicBlueprintValidator.Validate(blueprint, out var error))
                return Failure(LogicCoreBuildStatus.InvalidInput, error);
            if (!ValidateCats(blueprint.BoardSize, cats))
                return Failure(LogicCoreBuildStatus.InvalidInput,
                    "Cat placement violates row, column, or non-touching constraints.");

            var size = blueprint.BoardSize;
            var count = size * size;
            var owners = Enumerable.Repeat(-1, count).ToArray();
            var protectedCells = new bool[count];
            var catCells = new int[size];
            for (var region = 0; region < size; region++)
            {
                var cell = cats[region].Row * size + cats[region].Col;
                catCells[region] = cell;
                owners[cell] = region;
                protectedCells[cell] = true;
            }

            foreach (var anchor in blueprint.Anchors)
            {
                if (!anchor.Protected) continue;
                var cell = anchor.Cell.Row * size + anchor.Cell.Col;
                if (owners[cell] >= 0 && owners[cell] != anchor.RegionId)
                    return Failure(LogicCoreBuildStatus.ConflictingAnchor,
                        $"Anchor {anchor.Id} conflicts at {anchor.Cell.Row},{anchor.Cell.Col}.");
                owners[cell] = anchor.RegionId;
                protectedCells[cell] = true;
            }

            foreach (var anchor in blueprint.Anchors
                         .Where(value => value.Protected)
                         .OrderBy(value => value.RegionId)
                         .ThenBy(value => value.Cell.Row)
                         .ThenBy(value => value.Cell.Col))
            {
                var start = anchor.Cell.Row * size + anchor.Cell.Col;
                if (!TryConnect(start, catCells[anchor.RegionId],
                        anchor.RegionId, size, owners, protectedCells,
                        catCells))
                    return Failure(LogicCoreBuildStatus.DisconnectedSeed,
                        $"Cannot connect anchor {anchor.Id} to its cat seed.");
            }

            var evidence = new List<LogicCoreRelationEvidence>();
            foreach (var relation in blueprint.Relations)
            {
                if (!ValidUnit(relation.Left, size) ||
                    !ValidUnit(relation.Right, size) || relation.Capacity <= 0)
                    return Failure(LogicCoreBuildStatus.ImpossibleRelation,
                        $"Relation {relation.Id} is outside the board or has invalid capacity.");
                var leftCell = FirstProtectedCell(
                    relation.Left, size, owners, protectedCells);
                var rightCell = FirstProtectedCell(
                    relation.Right, size, owners, protectedCells);
                if (leftCell < 0 || rightCell < 0)
                    return Failure(LogicCoreBuildStatus.ImpossibleRelation,
                        $"Relation {relation.Id} has no protected unit evidence.");
                evidence.Add(new LogicCoreRelationEvidence(relation.Id,
                    relation.Technique, leftCell, rightCell));
            }

            return new LogicCoreBuildResult(LogicCoreBuildStatus.Completed,
                new ProtectedLogicCore(size, owners, protectedCells),
                string.Empty, evidence);
        }

        private static bool TryConnect(
            int start,
            int goal,
            int owner,
            int size,
            int[] owners,
            bool[] protectedCells,
            IReadOnlyList<int> catCells)
        {
            var queue = new Queue<int>();
            var previous = Enumerable.Repeat(-2, owners.Length).ToArray();
            queue.Enqueue(start);
            previous[start] = -1;
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                if (cell == goal) break;
                var row = cell / size;
                var column = cell % size;
                for (var direction = 0; direction < 4; direction++)
                {
                    var nextRow = row + RowOffsets[direction];
                    var nextColumn = column + ColumnOffsets[direction];
                    if (nextRow < 0 || nextRow >= size || nextColumn < 0 ||
                        nextColumn >= size) continue;
                    var next = nextRow * size + nextColumn;
                    if (previous[next] != -2) continue;
                    if (owners[next] >= 0 && owners[next] != owner) continue;
                    if (catCells.Contains(next) && next != goal) continue;
                    previous[next] = cell;
                    queue.Enqueue(next);
                }
            }
            if (previous[goal] == -2) return false;
            for (var cell = goal; cell >= 0; cell = previous[cell])
            {
                owners[cell] = owner;
                protectedCells[cell] = true;
            }
            return true;
        }

        private static bool ValidateCats(
            int size,
            IReadOnlyList<CellPosition> cats)
        {
            if (cats.Count != size) return false;
            var rows = new HashSet<int>();
            var columns = new HashSet<int>();
            for (var i = 0; i < cats.Count; i++)
            {
                var cat = cats[i];
                if (cat.Row < 0 || cat.Row >= size || cat.Col < 0 ||
                    cat.Col >= size || !rows.Add(cat.Row) ||
                    !columns.Add(cat.Col)) return false;
                for (var j = 0; j < i; j++)
                    if (Math.Abs(cat.Row - cats[j].Row) <= 1 &&
                        Math.Abs(cat.Col - cats[j].Col) <= 1) return false;
            }
            return true;
        }

        private static bool ValidUnit(LogicUnitReference unit, int size) =>
            unit.Index >= 0 && unit.Index < size;

        private static int FirstProtectedCell(
            LogicUnitReference unit,
            int size,
            IReadOnlyList<int> owners,
            IReadOnlyList<bool> protectedCells)
        {
            for (var cell = 0; cell < owners.Count; cell++)
            {
                if (!protectedCells[cell]) continue;
                var matches = unit.Kind switch
                {
                    LogicUnitKind.Row => cell / size == unit.Index,
                    LogicUnitKind.Column => cell % size == unit.Index,
                    _ => owners[cell] == unit.Index
                };
                if (matches) return cell;
            }
            return -1;
        }

        private static LogicCoreBuildResult Failure(
            LogicCoreBuildStatus status,
            string detail) => new(status, null, detail);
    }
}
