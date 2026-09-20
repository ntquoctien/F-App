using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum LogicTechnique
    {
        UnitSingle,
        RegionLineLock,
        LineRegionLock,
        UnitSubsetLock,
        MultiUnitCapacity,
        ShallowContradiction,
        ChainedConstraintReasoning
    }

    public enum LogicUnitKind { Row, Column, Region }

    public enum LogicAnchorRole
    {
        CatSeed,
        RequiredCandidate,
        EliminatedCandidate,
        RelationEndpoint,
        AssumptionCandidate,
        ContradictionWitness
    }

    public enum BlueprintTransformKind
    {
        Identity,
        Rotate90,
        Rotate180,
        Rotate270,
        Mirror,
        MirrorRotate90,
        MirrorRotate180,
        MirrorRotate270
    }

    public readonly struct LogicUnitReference : IEquatable<LogicUnitReference>
    {
        public LogicUnitKind Kind { get; }
        public int Index { get; }

        public LogicUnitReference(LogicUnitKind kind, int index)
        {
            Kind = kind;
            Index = index;
        }

        public bool Equals(LogicUnitReference other) =>
            Kind == other.Kind && Index == other.Index;
        public override bool Equals(object value) =>
            value is LogicUnitReference other && Equals(other);
        public override int GetHashCode() => ((int)Kind * 397) ^ Index;
        public override string ToString() => $"{Kind}:{Index}";
    }

    public readonly struct LogicAnchor
    {
        public string Id { get; }
        public LogicAnchorRole Role { get; }
        public CellPosition Cell { get; }
        public int RegionId { get; }
        public bool Protected { get; }

        public LogicAnchor(
            string id,
            LogicAnchorRole role,
            CellPosition cell,
            int regionId,
            bool protect = true)
        {
            Id = id ?? string.Empty;
            Role = role;
            Cell = cell;
            RegionId = regionId;
            Protected = protect;
        }
    }

    public readonly struct LogicRelation
    {
        public string Id { get; }
        public LogicTechnique Technique { get; }
        public LogicUnitReference Left { get; }
        public LogicUnitReference Right { get; }
        public int Capacity { get; }

        public LogicRelation(
            string id,
            LogicTechnique technique,
            LogicUnitReference left,
            LogicUnitReference right,
            int capacity = 1)
        {
            Id = id ?? string.Empty;
            Technique = technique;
            Left = left;
            Right = right;
            Capacity = capacity;
        }
    }

    public readonly struct CatPlacementRequirement
    {
        public int Row { get; }
        public int PreferredColumn { get; }
        public int MinimumDistanceFromEdge { get; }
        public bool Required { get; }

        public CatPlacementRequirement(
            int row,
            int preferredColumn,
            int minimumDistanceFromEdge,
            bool required)
        {
            Row = row;
            PreferredColumn = preferredColumn;
            MinimumDistanceFromEdge = minimumDistanceFromEdge;
            Required = required;
        }
    }

    public readonly struct BlueprintCompletionConstraints
    {
        public bool RequireConnectedRegions { get; }
        public bool RequireOneCatPerRegion { get; }
        public bool PreserveProtectedCore { get; }
        public int MaximumRegionSizeDeviation { get; }
        public int MaximumSnakeLength { get; }

        public BlueprintCompletionConstraints(
            bool connected,
            bool oneCatPerRegion,
            bool preserveCore,
            int maximumRegionSizeDeviation,
            int maximumSnakeLength)
        {
            RequireConnectedRegions = connected;
            RequireOneCatPerRegion = oneCatPerRegion;
            PreserveProtectedCore = preserveCore;
            MaximumRegionSizeDeviation = maximumRegionSizeDeviation;
            MaximumSnakeLength = maximumSnakeLength;
        }
    }

    public sealed class LogicBlueprint
    {
        private readonly LogicTechnique[] requiredLogic;
        private readonly LogicTechnique[] forbiddenLowerTierLogic;
        private readonly LogicUnitReference[] requiredUnits;
        private readonly LogicAnchor[] anchors;
        private readonly LogicRelation[] relations;
        private readonly CatPlacementRequirement[] catRequirements;

        public string BlueprintId { get; }
        public int BoardSize { get; }
        public DifficultyRank TargetTier { get; }
        public int Variant { get; }
        public BlueprintTransformKind Transform { get; }
        public IReadOnlyList<LogicTechnique> RequiredLogic => requiredLogic;
        public IReadOnlyList<LogicTechnique> ForbiddenLowerTierLogic =>
            forbiddenLowerTierLogic;
        public IReadOnlyList<LogicUnitReference> RequiredUnits => requiredUnits;
        public IReadOnlyList<LogicAnchor> Anchors => anchors;
        public IReadOnlyList<LogicRelation> Relations => relations;
        public IReadOnlyList<CatPlacementRequirement> CatRequirements =>
            catRequirements;
        public BlueprintCompletionConstraints CompletionConstraints { get; }

        public LogicBlueprint(
            string id,
            int boardSize,
            DifficultyRank target,
            int variant,
            BlueprintTransformKind transform,
            IEnumerable<LogicTechnique> required,
            IEnumerable<LogicTechnique> forbidden,
            IEnumerable<LogicUnitReference> units,
            IEnumerable<LogicAnchor> sourceAnchors,
            IEnumerable<LogicRelation> sourceRelations,
            IEnumerable<CatPlacementRequirement> sourceCatRequirements,
            BlueprintCompletionConstraints completion)
        {
            BlueprintId = id ?? string.Empty;
            BoardSize = boardSize;
            TargetTier = target;
            Variant = variant;
            Transform = transform;
            requiredLogic = Stable(required);
            forbiddenLowerTierLogic = Stable(forbidden);
            requiredUnits = (units ?? Array.Empty<LogicUnitReference>())
                .OrderBy(value => value.Kind).ThenBy(value => value.Index)
                .ToArray();
            anchors = (sourceAnchors ?? Array.Empty<LogicAnchor>())
                .OrderBy(value => value.Cell.Row)
                .ThenBy(value => value.Cell.Col)
                .ThenBy(value => value.RegionId)
                .ThenBy(value => value.Id, StringComparer.Ordinal).ToArray();
            relations = (sourceRelations ?? Array.Empty<LogicRelation>())
                .OrderBy(value => value.Technique)
                .ThenBy(value => value.Left.Kind)
                .ThenBy(value => value.Left.Index)
                .ThenBy(value => value.Right.Kind)
                .ThenBy(value => value.Right.Index)
                .ThenBy(value => value.Id, StringComparer.Ordinal).ToArray();
            catRequirements = (sourceCatRequirements ??
                               Array.Empty<CatPlacementRequirement>())
                .OrderBy(value => value.Row)
                .ThenBy(value => value.PreferredColumn).ToArray();
            CompletionConstraints = completion;
        }

        public ProtectedLogicCore CreateProtectedCore()
        {
            var owners = Enumerable.Repeat(-1, BoardSize * BoardSize).ToArray();
            var mask = new bool[owners.Length];
            for (var i = 0; i < anchors.Length; i++)
            {
                var anchor = anchors[i];
                if (!anchor.Protected || !InBounds(anchor.Cell)) continue;
                var cell = anchor.Cell.Row * BoardSize + anchor.Cell.Col;
                owners[cell] = anchor.RegionId;
                mask[cell] = true;
            }
            return new ProtectedLogicCore(BoardSize, owners, mask);
        }

        private bool InBounds(CellPosition cell) =>
            cell.Row >= 0 && cell.Row < BoardSize &&
            cell.Col >= 0 && cell.Col < BoardSize;

        private static LogicTechnique[] Stable(
            IEnumerable<LogicTechnique> source) =>
            (source ?? Array.Empty<LogicTechnique>()).Distinct()
            .OrderBy(value => value).ToArray();
    }

    public static class BlueprintTransform
    {
        public static CellPosition Apply(
            CellPosition source,
            int size,
            BlueprintTransformKind transform)
        {
            var row = source.Row;
            var column = source.Col;
            var mirror = transform >= BlueprintTransformKind.Mirror;
            var rotation = (int)transform & 3;
            if (mirror) column = size - 1 - column;
            for (var turn = 0; turn < rotation; turn++)
            {
                var nextRow = column;
                column = size - 1 - row;
                row = nextRow;
            }
            return new CellPosition(row, column);
        }

        public static LogicUnitReference Apply(
            LogicUnitReference source,
            int size,
            BlueprintTransformKind transform)
        {
            if (source.Kind == LogicUnitKind.Region) return source;
            var referenceCell = source.Kind == LogicUnitKind.Row
                ? new CellPosition(source.Index, 0)
                : new CellPosition(0, source.Index);
            var transformed = Apply(referenceCell, size, transform);
            var swapsAxis = (((int)transform & 1) == 1);
            var kind = swapsAxis
                ? source.Kind == LogicUnitKind.Row
                    ? LogicUnitKind.Column
                    : LogicUnitKind.Row
                : source.Kind;
            return new LogicUnitReference(
                kind,
                kind == LogicUnitKind.Row
                    ? transformed.Row
                    : transformed.Col);
        }
    }

    public static class LogicBlueprintValidator
    {
        public static bool Validate(
            LogicBlueprint blueprint,
            out string error)
        {
            if (blueprint == null)
                return Fail("Blueprint is null.", out error);
            if (blueprint.BoardSize < 4)
                return Fail("Board size must be at least four.", out error);
            if (blueprint.TargetTier < DifficultyRank.R1 ||
                blueprint.TargetTier > DifficultyRank.R4)
                return Fail("Only R1-R4 are supported.", out error);
            if (string.IsNullOrWhiteSpace(blueprint.BlueprintId))
                return Fail("Blueprint id is empty.", out error);
            if (blueprint.RequiredLogic.Count == 0)
                return Fail("Required logic is empty.", out error);
            var cells = new Dictionary<int, int>();
            for (var i = 0; i < blueprint.Anchors.Count; i++)
            {
                var anchor = blueprint.Anchors[i];
                if (anchor.Cell.Row < 0 ||
                    anchor.Cell.Row >= blueprint.BoardSize ||
                    anchor.Cell.Col < 0 ||
                    anchor.Cell.Col >= blueprint.BoardSize)
                    return Fail($"Anchor {anchor.Id} is outside board.",
                        out error);
                if (anchor.RegionId < 0 ||
                    anchor.RegionId >= blueprint.BoardSize)
                    return Fail($"Anchor {anchor.Id} has invalid region.",
                        out error);
                var cell = anchor.Cell.Row * blueprint.BoardSize +
                           anchor.Cell.Col;
                if (anchor.Protected && cells.TryGetValue(
                        cell, out var owner) && owner != anchor.RegionId)
                    return Fail($"Protected anchor conflict at {cell}.",
                        out error);
                if (anchor.Protected) cells[cell] = anchor.RegionId;
            }
            error = string.Empty;
            return true;
        }

        private static bool Fail(string value, out string error)
        {
            error = value;
            return false;
        }
    }

    public static class LogicBlueprintProvider
    {
        public static IReadOnlyList<LogicBlueprint> Enumerate(
            int size,
            DifficultyRank tier,
            int seed,
            int maximum)
        {
            if (size < 4 || tier < DifficultyRank.R1 ||
                tier > DifficultyRank.R4 || maximum <= 0)
                return Array.Empty<LogicBlueprint>();
            var count = Math.Min(maximum, 8);
            var offset = Math.Abs(DeterministicRandom.DeriveSeed(
                seed, size * 31 + (int)tier * 17)) % 8;
            var values = new List<LogicBlueprint>(count);
            for (var ordinal = 0; ordinal < count; ordinal++)
            {
                var variant = ordinal & 1;
                var transform = (BlueprintTransformKind)
                    ((offset + ordinal) & 7);
                values.Add(Create(size, tier, variant, transform));
            }
            return values;
        }

        private static LogicBlueprint Create(
            int size,
            DifficultyRank tier,
            int variant,
            BlueprintTransformKind transform)
        {
            var baseRow = Math.Max(1, size / 2 - 1);
            var baseColumn = Math.Max(1, size / 2 - 1);
            var cells = tier switch
            {
                DifficultyRank.R1 => new[]
                {
                    new CellPosition(baseRow, baseColumn),
                    new CellPosition(baseRow + 1, baseColumn + 2)
                },
                DifficultyRank.R2 => new[]
                {
                    new CellPosition(baseRow, baseColumn),
                    new CellPosition(baseRow, baseColumn + 1),
                    new CellPosition(baseRow + 2, baseColumn + 1)
                },
                DifficultyRank.R3 => new[]
                {
                    new CellPosition(baseRow, baseColumn),
                    new CellPosition(baseRow, baseColumn + 2),
                    new CellPosition(baseRow + 2, baseColumn),
                    new CellPosition(baseRow + 2, baseColumn + 2)
                },
                _ => new[]
                {
                    new CellPosition(baseRow, baseColumn),
                    new CellPosition(baseRow, baseColumn + 2),
                    new CellPosition(baseRow + 2, baseColumn + 1),
                    new CellPosition(baseRow + 3, baseColumn + 3)
                }
            };
            var anchors = cells.Select((cell, index) =>
                new LogicAnchor(
                    $"A{index}",
                    index == 0
                            ? LogicAnchorRole.CatSeed
                            : LogicAnchorRole.RelationEndpoint,
                    BlueprintTransform.Apply(cell, size, transform),
                    index % size)).ToArray();
            var technique = tier switch
            {
                DifficultyRank.R1 => LogicTechnique.UnitSingle,
                DifficultyRank.R2 => variant == 0
                    ? LogicTechnique.RegionLineLock
                    : LogicTechnique.LineRegionLock,
                DifficultyRank.R3 => variant == 0
                    ? LogicTechnique.UnitSubsetLock
                    : LogicTechnique.MultiUnitCapacity,
                _ => LogicTechnique.ChainedConstraintReasoning
            };
            var left = BlueprintTransform.Apply(
                new LogicUnitReference(LogicUnitKind.Row, baseRow),
                size, transform);
            var right = BlueprintTransform.Apply(
                new LogicUnitReference(
                    tier == DifficultyRank.R2 && variant == 1
                        ? LogicUnitKind.Column
                        : LogicUnitKind.Region,
                    Math.Min(size - 1, baseColumn)),
                size, transform);
            var forbidden = tier switch
            {
                DifficultyRank.R1 => Array.Empty<LogicTechnique>(),
                DifficultyRank.R2 => new[] { LogicTechnique.UnitSingle },
                DifficultyRank.R3 => new[]
                {
                    LogicTechnique.UnitSingle,
                    LogicTechnique.RegionLineLock,
                    LogicTechnique.LineRegionLock
                },
                _ => new[]
                {
                    LogicTechnique.UnitSingle,
                    LogicTechnique.RegionLineLock,
                    LogicTechnique.LineRegionLock,
                    LogicTechnique.UnitSubsetLock,
                    LogicTechnique.MultiUnitCapacity
                }
            };
            return new LogicBlueprint(
                $"LF-{tier}-V{variant}-{transform}", size, tier, variant,
                transform, new[] { technique }, forbidden,
                new[] { left, right }, anchors,
                new[] { new LogicRelation("Primary", technique, left, right,
                    tier == DifficultyRank.R3 ? 2 : 1) },
                anchors.Where(value =>
                        value.Role == LogicAnchorRole.CatSeed)
                    .Select(value => new CatPlacementRequirement(
                        value.Cell.Row, value.Cell.Col, 0, false)),
                new BlueprintCompletionConstraints(
                    true, true, true, Math.Max(2, size / 2), size * 2));
        }
    }
}
