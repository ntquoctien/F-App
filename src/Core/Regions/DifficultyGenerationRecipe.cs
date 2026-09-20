using System;
using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public enum DifficultyConstructionDirection
    {
        Easier,
        Neutral,
        Harder
    }

    /// <summary>
    /// Construction bias only. It never assigns or certifies ActualDifficulty.
    /// All values scale from board size and are generic for N x N.
    /// </summary>
    public readonly struct DifficultyGenerationRecipe
    {
        public DifficultyRank TargetTier { get; }
        public int BalanceWeight { get; }
        public int CompactnessWeight { get; }
        public int NewRowSpanWeight { get; }
        public int NewColumnSpanWeight { get; }
        public int SeedAxisWeight { get; }
        public int GrowthConcentrationWeight { get; }
        public int FrontierNoise { get; }
        public int DesiredDependencyUnits { get; }
        public int LogicalScaffoldWeight { get; }

        public DifficultyGenerationRecipe(
            DifficultyRank targetTier,
            int balanceWeight,
            int compactnessWeight,
            int newRowSpanWeight,
            int newColumnSpanWeight,
            int seedAxisWeight,
            int growthConcentrationWeight,
            int frontierNoise,
            int desiredDependencyUnits,
            int logicalScaffoldWeight = 0)
        {
            TargetTier = targetTier;
            BalanceWeight = balanceWeight;
            CompactnessWeight = compactnessWeight;
            NewRowSpanWeight = newRowSpanWeight;
            NewColumnSpanWeight = newColumnSpanWeight;
            SeedAxisWeight = seedAxisWeight;
            GrowthConcentrationWeight = growthConcentrationWeight;
            FrontierNoise = frontierNoise;
            DesiredDependencyUnits = desiredDependencyUnits;
            LogicalScaffoldWeight = logicalScaffoldWeight;
        }

        public static DifficultyGenerationRecipe ForTier(
            DifficultyRank tier,
            int size)
        {
            var dependency = Math.Max(2, size / 2);
            return tier switch
            {
                // Concentrated growth intentionally leaves several seed
                // regions small, increasing deterministic singles.
                DifficultyRank.R1 => new DifficultyGenerationRecipe(
                    tier, -2, 8, -2, -2, 5, 12, 2, 1),
                // Regions tend to remain on a seed row/column, creating
                // Region↔Line locks without changing the rules.
                DifficultyRank.R2 => new DifficultyGenerationRecipe(
                    tier, 0, 0, 0, 0, 0, 0, 0, 2),
                // Balanced cross-unit spans encourage pair/capacity logic.
                DifficultyRank.R3 => new DifficultyGenerationRecipe(
                    tier, 0, 0, 0, 0, 0, 0, 0, dependency),
                // Thin irregular spans create a primary ambiguous dependency.
                DifficultyRank.R4 => new DifficultyGenerationRecipe(
                    tier, 0, 0, 0, 0, 0, 0, 0,
                    dependency + 1),
                // Woven, balanced Regions span both axes and minimize compact
                // local closure. This biases toward nested dependencies A→B.
                DifficultyRank.R5 => new DifficultyGenerationRecipe(
                    tier, 12, -10, 18, 18, -4, -4, 5,
                    dependency + Math.Max(2, size / 3), 140),
                _ => new DifficultyGenerationRecipe(
                    tier, 0, 0, 0, 0, 0, 0, 0, dependency)
            };
        }
    }

    public sealed class DifficultyStructureSignals
    {
        public int SingletonRegions { get; }
        public int LineConfinedRegions { get; }
        public int CrossAxisRegions { get; }
        public int BoundaryEdges { get; }
        public int EstimatedDependencyUnits { get; }
        public float RegionSizeVariance { get; }

        public DifficultyStructureSignals(
            int singletonRegions,
            int lineConfinedRegions,
            int crossAxisRegions,
            int boundaryEdges,
            int estimatedDependencyUnits,
            float regionSizeVariance)
        {
            SingletonRegions = singletonRegions;
            LineConfinedRegions = lineConfinedRegions;
            CrossAxisRegions = crossAxisRegions;
            BoundaryEdges = boundaryEdges;
            EstimatedDependencyUnits = estimatedDependencyUnits;
            RegionSizeVariance = regionSizeVariance;
        }
    }

    public static class DifficultyStructureEstimator
    {
        public static DifficultyStructureSignals Evaluate(
            int size,
            IReadOnlyList<int> regions)
        {
            if (size <= 0 || regions == null ||
                regions.Count != size * size)
                return new DifficultyStructureSignals(0, 0, 0, 0, 0, 0f);
            var ids = new List<int>();
            var counts = new List<int>();
            var rows = new List<HashSet<int>>();
            var columns = new List<HashSet<int>>();
            for (var cell = 0; cell < regions.Count; cell++)
            {
                var index = ids.IndexOf(regions[cell]);
                if (index < 0)
                {
                    ids.Add(regions[cell]);
                    counts.Add(0);
                    rows.Add(new HashSet<int>());
                    columns.Add(new HashSet<int>());
                    index = ids.Count - 1;
                }
                counts[index]++;
                rows[index].Add(cell / size);
                columns[index].Add(cell % size);
            }
            var singleton = 0;
            var lineConfined = 0;
            var crossAxis = 0;
            var dependency = 0;
            var mean = regions.Count / (float)Math.Max(1, ids.Count);
            var variance = 0f;
            for (var i = 0; i < ids.Count; i++)
            {
                if (counts[i] == 1) singleton++;
                if (rows[i].Count == 1 || columns[i].Count == 1)
                    lineConfined++;
                if (rows[i].Count >= 2 && columns[i].Count >= 2)
                    crossAxis++;
                dependency += Math.Min(rows[i].Count, columns[i].Count);
                var delta = counts[i] - mean;
                variance += delta * delta;
            }
            var boundaries = 0;
            for (var row = 0; row < size; row++)
            for (var column = 0; column < size; column++)
            {
                var cell = row * size + column;
                if (row + 1 < size && regions[cell] != regions[cell + size])
                    boundaries++;
                if (column + 1 < size && regions[cell] != regions[cell + 1])
                    boundaries++;
            }
            return new DifficultyStructureSignals(
                singleton,
                lineConfined,
                crossAxis,
                boundaries,
                dependency,
                variance / Math.Max(1, ids.Count));
        }
    }
}
