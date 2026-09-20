using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public sealed class LogicBlueprintFamilyDefinition
    {
        private readonly int[] kernelRegions;
        private readonly int[] kernelCatColumns;
        private readonly string[] requiredRelations;
        private readonly LogicTechnique[] requiredTechniques;
        private readonly LogicTechnique[] optionalTechniques;
        private readonly string[] forbiddenDegenerationPatterns;
        private readonly BlueprintTransformKind[] allowedTransforms;

        public string FamilyId { get; }
        public int FamilyVersion { get; }
        public DifficultyRank TargetTier { get; }
        public int CoreSize { get; }
        public int MinimumBoardSize { get; }
        public int MaximumBoardSize { get; }
        public LogicTechnique RequiredTechnique { get; }
        public bool ForbiddenLowerTierSolve { get; }
        public string DependencyGraph { get; }
        public string RequiredDependencyPattern { get; }
        public R4OpeningArchetype OpeningArchetype { get; }
        public bool ProtectEntireCore { get; }
        public IReadOnlyList<int> KernelRegions => kernelRegions;
        public IReadOnlyList<int> KernelCatColumns => kernelCatColumns;
        public IReadOnlyList<string> RequiredRelations => requiredRelations;
        public IReadOnlyList<LogicTechnique> RequiredTechniques =>
            requiredTechniques;
        public IReadOnlyList<LogicTechnique> OptionalTechniques =>
            optionalTechniques;
        public IReadOnlyList<string> ForbiddenDegenerationPatterns =>
            forbiddenDegenerationPatterns;
        public IReadOnlyList<BlueprintTransformKind> AllowedTransforms =>
            allowedTransforms;
        public BlueprintCompletionConstraints CompletionConstraints { get; }
        public string CanonicalSignature { get; }

        public LogicBlueprintFamilyDefinition(
            string familyId,
            int familyVersion,
            DifficultyRank targetTier,
            int coreSize,
            int minimumBoardSize,
            int maximumBoardSize,
            LogicTechnique requiredTechnique,
            bool forbiddenLowerTierSolve,
            string dependencyGraph,
            IReadOnlyList<int> regions,
            IReadOnlyList<int> catColumns,
            IReadOnlyList<string> relations,
            IReadOnlyList<BlueprintTransformKind> transforms,
            BlueprintCompletionConstraints completion,
            IReadOnlyList<LogicTechnique> requiredTechniqueSet = null,
            IReadOnlyList<LogicTechnique> optionalTechniqueSet = null,
            string requiredDependencyPattern = null,
            R4OpeningArchetype openingArchetype = R4OpeningArchetype.Unknown,
            IReadOnlyList<string> forbiddenPatterns = null)
        {
            FamilyId = familyId ?? string.Empty;
            FamilyVersion = familyVersion;
            TargetTier = targetTier;
            CoreSize = coreSize;
            MinimumBoardSize = minimumBoardSize;
            MaximumBoardSize = maximumBoardSize;
            RequiredTechnique = requiredTechnique;
            ForbiddenLowerTierSolve = forbiddenLowerTierSolve;
            DependencyGraph = dependencyGraph ?? string.Empty;
            RequiredDependencyPattern = requiredDependencyPattern ??
                                        DependencyGraph;
            OpeningArchetype = openingArchetype;
            ProtectEntireCore = true;
            kernelRegions = regions?.ToArray() ?? Array.Empty<int>();
            kernelCatColumns = catColumns?.ToArray() ?? Array.Empty<int>();
            requiredRelations = relations?.OrderBy(value => value,
                StringComparer.Ordinal).ToArray() ?? Array.Empty<string>();
            requiredTechniques = (requiredTechniqueSet ??
                new[] { requiredTechnique }).Distinct().OrderBy(value => value)
                .ToArray();
            optionalTechniques = optionalTechniqueSet?.Distinct()
                .OrderBy(value => value).ToArray() ??
                Array.Empty<LogicTechnique>();
            forbiddenDegenerationPatterns = forbiddenPatterns?
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .OrderBy(value => value, StringComparer.Ordinal).ToArray() ??
                Array.Empty<string>();
            allowedTransforms = transforms?.Distinct().OrderBy(value => value)
                .ToArray() ?? Array.Empty<BlueprintTransformKind>();
            CompletionConstraints = completion;
            CanonicalSignature = BlueprintFamilySignature.Build(this);
        }

        public bool Supports(int boardSize) => boardSize >= MinimumBoardSize &&
            boardSize <= MaximumBoardSize && boardSize >= CoreSize;
    }

    public static class BlueprintFamilySignature
    {
        public static string Build(LogicBlueprintFamilyDefinition family)
        {
            if (family == null || family.KernelRegions.Count !=
                family.CoreSize * family.CoreSize ||
                family.KernelCatColumns.Count != family.CoreSize)
                return string.Empty;
            var cats = family.KernelCatColumns.Select((column, row) =>
                new CellPosition(row, column)).ToArray();
            var topology = ExactDuplicateDetector.BuildCanonicalSignature(
                family.CoreSize, family.KernelRegions, cats);
            return string.Join("|", new[]
            {
                family.TargetTier.ToString(),
                family.RequiredTechnique.ToString(),
                string.Join(",", family.RequiredTechniques),
                family.OpeningArchetype.ToString(),
                family.DependencyGraph,
                topology
            });
        }
    }

    public static class LogicBlueprintFamilyRegistry
    {
        public const string LibraryVersion = "LogicFirstBlueprintLibraryV5";

        public static IReadOnlyList<string> LegacyInternalR4FamilyIds { get; } =
            new[]
            {
                "LF2-6X6-R4-SHALLOW-CONTRADICTION",
                "LF2-R4-ROW-CONTRADICTION",
                "LF2-R4-COLUMN-CONTRADICTION",
                "LF2-R4-REGION-CONTRADICTION",
                "LF2-R4-DELAYED-CONTRADICTION"
            };

        private static readonly BlueprintTransformKind[] AllTransforms =
            (BlueprintTransformKind[])Enum.GetValues(
                typeof(BlueprintTransformKind));

        private static readonly LogicBlueprintFamilyDefinition[] Families;

        static LogicBlueprintFamilyRegistry()
        {
            Families = new[]
            {
            Family6("LF2-6X6-R1-SINGLES", DifficultyRank.R1,
                LogicTechnique.UnitSingle,
                "RegionSingle>ColumnSingle>RowSingle", R1Six,
                new[] { 0,2,4,1,3,5 }, "six-by-six-singles"),
            Family6("LF2-6X6-R2-REGION-LINE", DifficultyRank.R2,
                LogicTechnique.RegionLineLock,
                "Region>LineLock>Single", R2Six,
                new[] { 3,1,4,2,0,5 }, "six-by-six-region-line"),
            Family6("LF2-6X6-R3-GROUP-CAPACITY", DifficultyRank.R3,
                LogicTechnique.UnitSubsetLock,
                "RegionPair>TwoLines>Single", R3Six,
                new[] { 4,1,5,3,0,2 }, "six-by-six-group-capacity"),
            Family6("LF3-6X6-R3-ROW-CAPACITY", DifficultyRank.R3,
                LogicTechnique.MultiUnitCapacity,
                "Regions>RowsCapacity>Single", R3SixB,
                new[] { 4,1,5,3,0,2 }, "six-by-six-row-capacity"),
            Family6("LF3-6X6-R3-COLUMN-CAPACITY", DifficultyRank.R3,
                LogicTechnique.MultiUnitCapacity,
                "Regions>ColumnsCapacity>Single", R3SixC,
                new[] { 4,1,5,3,0,2 }, "six-by-six-column-capacity"),
            Family6("LF3-6X6-R3-MIXED-CAPACITY", DifficultyRank.R3,
                LogicTechnique.UnitSubsetLock,
                "RegionSubset>LineCapacity>Single", R3SixD,
                new[] { 4,1,5,3,0,2 }, "six-by-six-mixed-capacity"),
            Family5("LF3-R4-ROW-TO-COLUMN-CHAIN", DifficultyRank.R4,
                "RowCapacity>RegionLock>ColumnCapacity>Single",
                "row-column-chain", R4RowToColumnFive,
                opening: R4OpeningArchetype.SingletonTrigger,
                required: new[] { LogicTechnique.MultiUnitCapacity,
                    LogicTechnique.RegionLineLock }),
            Family5("LF3-R4-COLUMN-TO-ROW-CHAIN", DifficultyRank.R4,
                "ColumnCapacity>RegionLock>RowCapacity>Single",
                "column-row-chain", R4ColumnToRowFive,
                opening: R4OpeningArchetype.SingletonTrigger,
                required: new[] { LogicTechnique.MultiUnitCapacity,
                    LogicTechnique.RegionLineLock }),
            Family5("LF3-R4-LOCK-TO-CAPACITY-CHAIN", DifficultyRank.R4,
                "RegionLineLock>UnitSubsetLock>Capacity>Single",
                "lock-capacity-chain", R4LockToCapacityFive,
                opening: R4OpeningArchetype.SingletonTrigger,
                required: new[] { LogicTechnique.RegionLineLock,
                    LogicTechnique.MultiUnitCapacity }),
            Family5("LF3-R4-SUBSET-TO-CAPACITY-CHAIN", DifficultyRank.R4,
                "UnitSubsetLock>LineRegionLock>Capacity>Single",
                "subset-capacity-chain", R4SubsetToCapacityFive, 6,
                R4OpeningArchetype.SingletonTrigger,
                new[] { LogicTechnique.UnitSubsetLock,
                    LogicTechnique.MultiUnitCapacity }),
            Family5("LF5-R4-ROW-TO-COLUMN-NO-SINGLE", DifficultyRank.R4,
                "RowCapacity>RegionLock>ColumnCapacity>Single",
                "row-column-no-single", R4RowToColumnFive,
                opening: R4OpeningArchetype.LockFirst,
                required: new[] { LogicTechnique.MultiUnitCapacity,
                    LogicTechnique.RegionLineLock }, noSingleton: true),
            Family5("LF5-R4-COLUMN-TO-ROW-NO-SINGLE", DifficultyRank.R4,
                "ColumnCapacity>RegionLock>RowCapacity>Single",
                "column-row-no-single", R4ColumnToRowFive,
                opening: R4OpeningArchetype.LockFirst,
                required: new[] { LogicTechnique.MultiUnitCapacity,
                    LogicTechnique.RegionLineLock }, noSingleton: true),
            Family5("LF5-R4-LOCK-CAPACITY-NO-SINGLE", DifficultyRank.R4,
                "RegionLineLock>Capacity>RegionLineLock>Single",
                "lock-capacity-no-single", R4LockToCapacityFive,
                opening: R4OpeningArchetype.LockFirst,
                required: new[] { LogicTechnique.RegionLineLock,
                    LogicTechnique.MultiUnitCapacity }, noSingleton: true),
            Family5("LF5-R4-CROSSAXIS-CAPACITY-NO-SINGLE", DifficultyRank.R4,
                "RegionLock>Capacity>CrossAxisLock>Single",
                "crossaxis-capacity-no-single", R4SubsetToCapacityFive, 12,
                R4OpeningArchetype.LockFirst,
                new[] { LogicTechnique.RegionLineLock,
                    LogicTechnique.MultiUnitCapacity }, true),

            Family("LF2-R1-REGION-FIRST", DifficultyRank.R1,
                LogicTechnique.UnitSingle,
                "RegionSingle>ColumnSingle>RowSingle", R1A,
                new[] { 6,0,2,4,1,3,5 }, "region-chain"),
            Family("LF2-R1-LINE-FIRST", DifficultyRank.R1,
                LogicTechnique.UnitSingle,
                "RowSingle>RegionSingle>ColumnSingle", R1B,
                new[] { 6,4,1,3,5,2,0 }, "line-chain"),
            Family("LF2-R1-ALTERNATING", DifficultyRank.R1,
                LogicTechnique.UnitSingle,
                "RegionSingle>ColumnSingle>RowSingle>RegionSingle", R1C,
                new[] { 0,6,2,4,1,3,5 }, "alternating-chain"),

            Family("LF2-R2-REGION-ROW", DifficultyRank.R2,
                LogicTechnique.RegionLineLock,
                "Region>RowLock>Single", R2A,
                new[] { 2,5,3,1,6,4,0 }, "region-row"),
            Family("LF2-R2-REGION-COLUMN", DifficultyRank.R2,
                LogicTechnique.RegionLineLock,
                "Region>ColumnLock>Single", R2B,
                new[] { 5,0,3,6,2,4,1 }, "region-column"),
            Family("LF2-R2-LINE-REGION", DifficultyRank.R2,
                LogicTechnique.LineRegionLock,
                "Line>RegionLock>RegionSingle", R2C,
                new[] { 2,5,3,1,4,6,0 }, "line-region"),

            Family("LF2-R3-TWO-REGION-SUBSET", DifficultyRank.R3,
                LogicTechnique.UnitSubsetLock,
                "RegionPair>TwoLines>Single", R3A,
                new[] { 4,1,5,3,0,2,6 }, "two-region-subset"),
            Family("LF2-R3-MULTI-ROW-CAPACITY", DifficultyRank.R3,
                LogicTechnique.MultiUnitCapacity,
                "Regions>RowsCapacity>RegionLock", R3B,
                new[] { 4,1,5,3,0,2,6 }, "multi-row-capacity"),
            Family("LF2-R3-MULTI-COLUMN-CAPACITY", DifficultyRank.R3,
                LogicTechnique.MultiUnitCapacity,
                "Regions>ColumnsCapacity>LineLock", R3C,
                new[] { 4,1,5,3,0,2,6 }, "multi-column-capacity"),
            Family("LF2-R3-MIXED-CAPACITY", DifficultyRank.R3,
                LogicTechnique.MultiUnitCapacity,
                "RegionSubset>RowCapacity>ColumnUnlock", R3D,
                new[] { 4,1,5,3,0,2,6 }, "mixed-capacity"),

            // R4 families are registered above with a five-by-five certified
            // chained kernel and support every production board size.
            };
        }

        public static IReadOnlyList<LogicBlueprintFamilyDefinition> All =>
            Families;

        public static IReadOnlyList<LogicBlueprintFamilyDefinition> Compatible(
            int boardSize,
            DifficultyRank tier) => Families.Where(value =>
                value.TargetTier == tier && value.Supports(boardSize)).ToArray();

        public static bool TryGet(
            string familyId,
            out LogicBlueprintFamilyDefinition family)
        {
            family = Families.FirstOrDefault(value => string.Equals(
                value.FamilyId, familyId, StringComparison.Ordinal));
            return family != null;
        }

        public static bool Validate(out string error)
        {
            if (Families.Any(value => string.IsNullOrWhiteSpace(value.FamilyId) ||
                value.FamilyVersion <= 0 || value.CoreSize < 4 ||
                value.KernelRegions.Count != value.CoreSize * value.CoreSize ||
                value.KernelCatColumns.Count != value.CoreSize ||
                value.AllowedTransforms.Count == 0 ||
                string.IsNullOrWhiteSpace(value.CanonicalSignature)))
                return Fail("Family metadata is incomplete.", out error);
            if (Families.Select(value => value.FamilyId).Distinct(
                    StringComparer.Ordinal).Count() != Families.Length)
                return Fail("Family IDs are not unique.", out error);
            if (Families.Select(value => value.CanonicalSignature).Distinct(
                    StringComparer.Ordinal).Count() != Families.Length)
                return Fail("A transformed or relabelled family alias exists.",
                    out error);
            var expected = new Dictionary<DifficultyRank, int>
            {
                { DifficultyRank.R1, 3 }, { DifficultyRank.R2, 3 },
                { DifficultyRank.R3, 4 }, { DifficultyRank.R4, 8 }
            };
            foreach (var pair in expected)
                if (Families.Count(value => value.TargetTier == pair.Key) <
                    pair.Value)
                    return Fail($"{pair.Key} has fewer than {pair.Value} families.",
                        out error);
            error = string.Empty;
            return true;
        }

        private static bool Fail(string detail, out string error)
        {
            error = detail;
            return false;
        }

        private static LogicBlueprintFamilyDefinition Family(
            string id,
            DifficultyRank tier,
            LogicTechnique technique,
            string dependency,
            int[] regions,
            int[] cats,
            string relation) => new(id, 1, tier, 7, 7, 12, technique,
            tier > DifficultyRank.R1, dependency, regions, cats,
            new[] { relation }, AllTransforms,
            new BlueprintCompletionConstraints(true, true, true, 6, 24));

        private static LogicBlueprintFamilyDefinition Family6(
            string id,
            DifficultyRank tier,
            LogicTechnique technique,
            string dependency,
            int[] regions,
            int[] cats,
            string relation) => new(id, 1, tier, 6, 6, 6, technique,
            tier > DifficultyRank.R1, dependency, regions, cats,
            new[] { relation }, AllTransforms,
            new BlueprintCompletionConstraints(true, true, true, 6, 24));

        private static LogicBlueprintFamilyDefinition Family5(
            string id,
            DifficultyRank tier,
            string dependency,
            string relation,
            int[] regions,
            int maximumBoardSize = 12,
            R4OpeningArchetype opening = R4OpeningArchetype.NoForcedStarter,
            IReadOnlyList<LogicTechnique> required = null,
            bool noSingleton = false) => new(id, 2, tier, 5, 6,
            maximumBoardSize,
            LogicTechnique.ChainedConstraintReasoning, true, dependency,
            regions, new[] { 1,4,2,0,3 }, new[] { relation },
            AllTransforms,
            new BlueprintCompletionConstraints(true, true, true, 6, 24),
            required ?? new[] { LogicTechnique.ChainedConstraintReasoning },
            new[] { LogicTechnique.UnitSubsetLock,
                LogicTechnique.MultiUnitCapacity,
                LogicTechnique.RegionLineLock,
                LogicTechnique.LineRegionLock }, dependency, opening,
            noSingleton
                ? new[] { "single-breakthrough-collapse",
                    "lower-tier-leak", "singleton-opening" }
                : new[] { "single-breakthrough-collapse",
                    "lower-tier-leak" });

        private static readonly int[] R1Six =
        {
            0,3,1,2,2,2, 3,3,1,1,2,2, 3,3,1,2,2,3,
            3,3,3,3,3,3, 3,3,3,4,4,3, 3,3,3,3,4,5
        };

        private static readonly int[] R4RowToColumnFive =
        {
            0,0,0,0,1,
            0,0,0,1,1,
            0,0,2,1,1,
            3,3,2,4,4,
            3,3,3,4,4
        };

        private static readonly int[] R4ColumnToRowFive =
        {
            0,0,0,0,1,
            0,0,1,1,1,
            0,0,2,1,1,
            3,3,2,4,4,
            3,3,3,4,4
        };

        private static readonly int[] R4LockToCapacityFive =
        {
            0,0,0,0,1,
            0,0,0,1,1,
            0,0,2,2,1,
            3,3,2,4,4,
            3,3,3,4,4
        };

        private static readonly int[] R4SubsetToCapacityFive =
        {
            0,0,0,0,1,
            0,0,0,1,1,
            0,0,2,1,1,
            3,3,2,4,1,
            3,3,3,4,4
        };

        private static readonly int[] R2Six =
        {
            1,1,0,0,3,3, 3,1,3,3,2,3, 3,3,3,3,2,3,
            3,3,3,3,3,3, 4,3,3,3,3,3, 3,3,3,3,3,5
        };

        private static readonly int[] R3Six =
        {
            0,0,0,0,1,1, 0,0,0,0,1,1, 0,2,2,2,3,3,
            4,4,4,2,2,2, 4,4,4,4,4,2, 4,4,5,5,4,4
        };

        private static readonly int[] R4Six =
        {
            0,0,0,0,3,3, 0,3,1,1,3,3, 3,3,3,3,3,2,
            3,3,3,3,3,3, 3,3,3,3,4,3, 3,5,3,3,3,3
        };

        private static readonly int[] R3SixB =
        {
            0,0,0,0,1,1, 0,0,0,0,0,1, 0,2,2,2,3,3,
            4,4,4,2,2,2, 4,4,4,4,4,2, 4,4,5,5,4,4
        };

        private static readonly int[] R3SixC =
        {
            0,0,0,0,1,1, 0,0,0,0,1,1, 2,2,2,2,3,3,
            4,4,4,2,2,2, 4,4,4,4,4,2, 4,4,5,5,4,4
        };

        private static readonly int[] R3SixD =
        {
            0,0,0,0,1,1, 0,0,0,0,1,1, 4,2,2,2,3,3,
            4,4,4,2,2,2, 4,4,4,4,4,2, 4,4,5,5,4,4
        };

        private static readonly int[] R1A =
        {
            5,5,5,5,5,5,6, 5,4,3,3,3,3,0, 4,4,4,3,3,3,0,
            3,3,3,3,3,3,0, 3,2,2,2,3,3,0, 3,2,1,1,3,3,0,
            2,2,2,1,3,0,0
        };
        private static readonly int[] R1B =
        {
            5,5,5,5,5,5,6, 3,3,5,5,5,3,0, 3,4,3,3,3,3,0,
            3,3,3,3,3,3,0, 3,2,1,1,3,0,0, 3,2,1,1,3,3,0,
            2,2,2,1,3,3,0
        };
        private static readonly int[] R1C =
        {
            5,5,5,5,5,3,3, 3,3,3,3,3,3,6, 3,4,4,3,3,3,0,
            3,3,3,3,3,3,0, 3,2,2,3,3,3,0, 2,2,2,1,3,3,0,
            2,2,1,1,1,0,0
        };
        private static readonly int[] R2A =
        {
            6,6,6,6,6,5,5, 6,6,6,6,6,5,5, 3,3,3,4,5,5,5,
            3,3,3,5,5,5,5, 3,3,5,5,5,5,2, 3,3,3,1,1,1,2,
            0,3,1,1,1,1,2
        };
        private static readonly int[] R2B =
        {
            6,6,6,6,6,5,5, 6,6,3,6,6,6,5, 3,6,3,4,5,5,5,
            3,3,3,1,1,5,2, 3,3,3,1,5,5,2, 3,3,3,1,1,1,2,
            3,0,3,1,1,1,2
        };
        private static readonly int[] R2C =
        {
            6,6,6,6,5,5,5, 3,3,3,6,6,5,5, 3,3,3,4,5,5,5,
            3,3,3,5,5,5,5, 3,3,1,1,1,1,5, 3,3,3,1,1,1,2,
            0,3,1,1,1,1,2
        };
        private static readonly int[] R3A =
        {
            5,5,5,5,6,6,6, 5,5,5,5,6,6,6, 5,3,3,3,4,4,4,
            2,2,2,3,3,3,4, 2,2,2,2,2,3,3, 2,2,1,1,2,2,2,
            1,1,1,1,2,2,0
        };
        private static readonly int[] R3B =
        {
            5,5,5,5,6,6,6, 5,5,5,5,5,6,6, 5,3,3,3,4,4,4,
            2,2,2,3,3,3,4, 2,2,2,2,2,3,3, 2,2,1,1,2,2,2,
            1,1,1,1,2,2,0
        };
        private static readonly int[] R3C =
        {
            5,5,5,5,6,6,6, 5,5,5,5,6,6,4, 5,3,3,3,4,4,4,
            2,2,2,3,3,3,4, 2,2,2,2,2,3,3, 2,2,1,1,2,2,2,
            1,1,1,1,2,2,0
        };
        private static readonly int[] R3D =
        {
            5,5,5,5,6,6,6, 5,5,5,5,6,6,6, 2,3,3,3,4,4,4,
            2,2,2,3,3,3,4, 2,2,2,2,2,3,3, 2,2,1,1,2,2,2,
            1,1,1,1,2,2,0
        };
        private static readonly int[] R4A =
        {
            5,5,5,6,6,4,4, 5,5,5,4,4,4,4, 3,3,5,4,4,4,4,
            3,3,3,3,4,4,0, 3,3,3,3,4,2,0, 1,3,3,2,2,2,0,
            3,3,3,3,3,0,0
        };
        private static readonly int[] R4B =
        {
            5,5,5,5,6,4,4, 3,5,5,4,4,4,4, 3,3,5,5,4,4,4,
            3,3,5,4,4,4,0, 3,3,3,4,4,2,0, 1,3,3,2,2,2,0,
            1,3,3,3,3,2,0
        };
        private static readonly int[] R4C =
        {
            3,5,5,6,4,4,4, 3,5,5,5,4,4,4, 3,3,5,4,4,4,0,
            3,4,4,4,4,0,0, 3,3,3,3,2,2,0, 1,3,2,2,2,2,0,
            3,3,3,3,3,0,0
        };
        private static readonly int[] R4D =
        {
            5,5,5,5,6,4,4, 3,5,5,5,4,4,4, 3,3,5,4,4,4,4,
            3,3,3,4,4,2,0, 3,3,3,3,4,2,0, 1,3,2,2,2,2,0,
            3,3,3,3,3,0,0
        };
    }

    public sealed class LogicBlueprintFamilyUsageState
    {
        private readonly SortedDictionary<string, int> uses = new(
            StringComparer.Ordinal);
        private readonly SortedDictionary<string, int> duplicates = new(
            StringComparer.Ordinal);
        private readonly SortedDictionary<string, int> variants = new(
            StringComparer.Ordinal);
        private readonly SortedDictionary<string, int> openings = new(
            StringComparer.Ordinal);
        private readonly SortedDictionary<string, int> logicSignatures = new(
            StringComparer.Ordinal);
        private readonly SortedDictionary<string, int> topologySignatures =
            new(StringComparer.Ordinal);
        private readonly SortedDictionary<string, int> catSignatures = new(
            StringComparer.Ordinal);
        private readonly SortedDictionary<string, int> breakthroughPatterns =
            new(StringComparer.Ordinal);

        public IReadOnlyDictionary<string, int> FamilyUsage => uses;
        public IReadOnlyDictionary<string, int> DuplicatePressure => duplicates;
        public IReadOnlyDictionary<string, int> VariantUsage => variants;
        public IReadOnlyDictionary<string, int> OpeningUsage => openings;
        public IReadOnlyDictionary<string, int> LogicSignatureUsage =>
            logicSignatures;
        public IReadOnlyDictionary<string, int> TopologySignatureUsage =>
            topologySignatures;
        public IReadOnlyDictionary<string, int> CatSignatureUsage =>
            catSignatures;
        public IReadOnlyDictionary<string, int> BreakthroughPatternUsage =>
            breakthroughPatterns;

        public int Uses(string familyId) => Value(uses, familyId);

        public LogicBlueprintFamilyUsageState Snapshot()
        {
            var result = new LogicBlueprintFamilyUsageState();
            Copy(uses, result.uses);
            Copy(duplicates, result.duplicates);
            Copy(variants, result.variants);
            Copy(openings, result.openings);
            Copy(logicSignatures, result.logicSignatures);
            Copy(topologySignatures, result.topologySignatures);
            Copy(catSignatures, result.catSignatures);
            Copy(breakthroughPatterns, result.breakthroughPatterns);
            return result;
        }

        private static void Copy(SortedDictionary<string, int> source,
            SortedDictionary<string, int> destination)
        {
            foreach (var item in source) destination.Add(item.Key, item.Value);
        }
        public int Duplicates(string familyId) => Value(duplicates, familyId);
        public int VariantUses(string familyId, int variant) =>
            Value(variants, familyId + ":" + variant);
        public int OpeningUses(R4OpeningArchetype opening) =>
            Value(openings, opening.ToString());

        public void RecordUse(string familyId, int variant)
        {
            Increment(uses, familyId);
            Increment(variants, familyId + ":" + variant);
        }

        public void RecordDuplicate(string familyId) =>
            Increment(duplicates, familyId);

        public void RecordOutcome(
            R4ProductionAnalysis analysis,
            int size,
            IReadOnlyList<int> regions,
            IReadOnlyList<CellPosition> cats)
        {
            if (analysis == null || analysis.Status ==
                R4ProductionQualityStatus.NotEvaluated) return;
            Increment(openings, analysis.OpeningArchetype.ToString());
            Increment(logicSignatures, analysis.NormalizedLogicSignature);
            var sizes = Enumerable.Range(0, size).Select(region =>
                    regions.Count(value => value == region))
                .OrderBy(value => value);
            Increment(topologySignatures, string.Join(",", sizes));
            Increment(catSignatures, string.Join(",", cats
                .OrderBy(value => value.Row).Select(value => value.Col)));
            Increment(breakthroughPatterns,
                $"B{analysis.AdvancedBreakthroughCount}:" +
                $"C{analysis.PostBreakthroughForcedCascadeMax}");
        }

        private static int Value(
            IDictionary<string, int> source,
            string key) => key != null && source.TryGetValue(key, out var value)
                ? value : 0;

        private static void Increment(
            IDictionary<string, int> source,
            string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            source.TryGetValue(key, out var value);
            source[key] = value + 1;
        }
    }

    public static class LogicBlueprintFamilySelector
    {
        public static IReadOnlyList<LogicBlueprintFamilyDefinition> Order(
            int boardSize,
            DifficultyRank tier,
            int seed,
            LogicBlueprintFamilyUsageState state)
        {
            state ??= new LogicBlueprintFamilyUsageState();
            return LogicBlueprintFamilyRegistry.Compatible(boardSize, tier)
                .OrderBy(value => state.Uses(value.FamilyId) +
                                  state.Duplicates(value.FamilyId) * 4 +
                                  state.OpeningUses(
                                      value.OpeningArchetype))
                .ThenBy(value => state.Duplicates(value.FamilyId))
                .ThenBy(value => state.Uses(value.FamilyId))
                .ThenBy(value => Math.Abs(DeterministicRandom.DeriveSeed(
                    seed, StableId(value.FamilyId))))
                .ThenBy(value => value.FamilyId, StringComparer.Ordinal)
                .ToArray();
        }

        private static int StableId(string value)
        {
            unchecked
            {
                var result = 17;
                for (var index = 0; index < (value?.Length ?? 0); index++)
                    result = result * 31 + value[index];
                return result;
            }
        }
    }
}
