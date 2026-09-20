using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum SingletonContributionStatus
    {
        NotApplicable,
        Unknown,
        TriggeredAdvancedDeduction
    }

    public sealed class RegionTopologyMetrics
    {
        public static readonly RegionTopologyMetrics Invalid = new(
            false, 0, 0, 0, 0, 0f, 0f, 0f, 0, 0, 0);

        public bool IsValid { get; }
        public int RegionCount { get; }
        public int SingletonRegionCount { get; }
        public int MinimumRegionSize { get; }
        public int MinimumNonSingletonRegionSize { get; }
        public int MaximumRegionSize { get; }
        public float AverageRegionSize { get; }
        public float RegionSizeVariance { get; }
        public float RegionSizeImbalance { get; }
        public int InitialRowSingleCount { get; }
        public int InitialColumnSingleCount { get; }
        public int InitialRegionSingleCount { get; }
        // Generated boards start pristine: there are no givens or pre-blocked
        // cells, so a row/column initially has N candidates. Only a one-cell
        // region can expose a cat before the first propagation step.
        public int InitialForcedCatCount => InitialRegionSingleCount;

        public RegionTopologyMetrics(
            bool isValid,
            int regionCount,
            int singletonRegionCount,
            int minimumRegionSize,
            int maximumRegionSize,
            float averageRegionSize,
            float regionSizeVariance,
            float regionSizeImbalance,
            int initialRowSingleCount,
            int initialColumnSingleCount,
            int initialRegionSingleCount,
            int minimumNonSingletonRegionSize = 0)
        {
            IsValid = isValid;
            RegionCount = regionCount;
            SingletonRegionCount = singletonRegionCount;
            MinimumRegionSize = minimumRegionSize;
            MinimumNonSingletonRegionSize = minimumNonSingletonRegionSize;
            MaximumRegionSize = maximumRegionSize;
            AverageRegionSize = averageRegionSize;
            RegionSizeVariance = regionSizeVariance;
            RegionSizeImbalance = regionSizeImbalance;
            InitialRowSingleCount = initialRowSingleCount;
            InitialColumnSingleCount = initialColumnSingleCount;
            InitialRegionSingleCount = initialRegionSingleCount;
        }
    }

    public static class RegionTopologyMetricsCalculator
    {
        public static RegionTopologyMetrics Calculate(
            int size,
            IReadOnlyList<int> regionIds)
        {
            if (size <= 0 || regionIds == null ||
                regionIds.Count != size * size)
                return RegionTopologyMetrics.Invalid;

            var sizes = regionIds.GroupBy(value => value)
                .OrderBy(group => group.Key)
                .Select(group => group.Count()).ToArray();
            if (sizes.Length == 0) return RegionTopologyMetrics.Invalid;

            var average = sizes.Average();
            var variance = sizes.Average(value =>
                (value - average) * (value - average));
            var singletons = sizes.Count(value => value == 1);
            var nonSingletons = sizes.Where(value => value > 1).ToArray();
            return new RegionTopologyMetrics(
                sizes.Length == size,
                sizes.Length,
                singletons,
                sizes.Min(),
                sizes.Max(),
                (float)average,
                (float)variance,
                average <= 0d ? 0f :
                    (float)(Math.Sqrt(variance) / average),
                0,
                0,
                singletons,
                nonSingletons.Length == 0 ? 0 : nonSingletons.Min());
        }
    }

    public static class R4ProductionTopologyPolicy
    {
        public const int MaximumSingletonRegions = 1;
        public const int MinimumNonSingletonRegionSize = 2;
        public const float MaximumRegionAverageMultiplier = 3.75f;
        public const float MaximumNormalizedImbalance = 1.35f;

        public static int MaximumRegionSize(int size) =>
            Math.Max(2, (int)Math.Ceiling(
                size * MaximumRegionAverageMultiplier));

        public static LogicFirstFailureCode Validate(
            int size,
            RegionTopologyMetrics metrics,
            out string detail)
        {
            if (metrics == null || !metrics.IsValid)
            {
                detail = "R4 topology does not contain exactly N regions.";
                return LogicFirstFailureCode.R4TopologyNotScalable;
            }
            if (metrics.SingletonRegionCount > MaximumSingletonRegions)
            {
                detail = $"R4 has {metrics.SingletonRegionCount} singleton " +
                         $"regions; maximum is {MaximumSingletonRegions}.";
                return LogicFirstFailureCode.TooManySingletonRegions;
            }
            if (metrics.MinimumNonSingletonRegionSize > 0 &&
                metrics.MinimumNonSingletonRegionSize <
                MinimumNonSingletonRegionSize)
            {
                detail = "A non-singleton R4 region is smaller than the " +
                         $"minimum {MinimumNonSingletonRegionSize}.";
                return LogicFirstFailureCode.RegionTooSmall;
            }
            if (metrics.InitialRegionSingleCount > MaximumSingletonRegions ||
                metrics.InitialForcedCatCount > MaximumSingletonRegions)
            {
                detail = $"R4 exposes {metrics.InitialForcedCatCount} cats " +
                         "directly in the pristine board.";
                return LogicFirstFailureCode.InitialForcedExposureTooHigh;
            }
            var maximum = MaximumRegionSize(size);
            if (metrics.MaximumRegionSize > maximum)
            {
                detail = $"Largest R4 region has {metrics.MaximumRegionSize} " +
                         $"cells; normalized limit is {maximum}.";
                return LogicFirstFailureCode.RegionTooLarge;
            }
            if (metrics.RegionSizeImbalance > MaximumNormalizedImbalance)
            {
                detail = $"Normalized R4 region imbalance is " +
                         $"{metrics.RegionSizeImbalance:0.000}; maximum is " +
                         $"{MaximumNormalizedImbalance:0.000}.";
                return LogicFirstFailureCode.RegionSizeImbalanceTooHigh;
            }
            detail = string.Empty;
            return LogicFirstFailureCode.None;
        }
    }

    public static class R4SingletonContributionAnalyzer
    {
        public static SingletonContributionStatus Analyze(
            IReadOnlyList<int> regionIds,
            HumanSolveResult human)
        {
            if (regionIds == null) return SingletonContributionStatus.Unknown;
            var singletonRegions = regionIds.GroupBy(value => value)
                .Where(group => group.Count() == 1)
                .Select(group => group.Key).ToArray();
            if (singletonRegions.Length == 0)
                return SingletonContributionStatus.NotApplicable;
            if (singletonRegions.Length != 1 || human?.Trace == null)
                return SingletonContributionStatus.Unknown;

            var trigger = human.Trace.OrderBy(step => step.Index)
                .FirstOrDefault(step => step.IsPlacement &&
                    step.Rule == HumanRuleType.RegionSingle &&
                    step.Region == singletonRegions[0]);
            if (trigger == null) return SingletonContributionStatus.Unknown;

            var descendants = new HashSet<int> { trigger.Index };
            foreach (var step in human.Trace.OrderBy(value => value.Index))
            {
                if (!step.ParentStepIds.Any(descendants.Contains)) continue;
                descendants.Add(step.Index);
                if (step.RuleTier >= DifficultyRank.R2 &&
                    (step.Rule == HumanRuleType.RegionLineLock ||
                     step.Rule == HumanRuleType.LineRegionLock ||
                     step.Rule == HumanRuleType.UnitSubsetLock ||
                     step.Rule == HumanRuleType.MultiUnitCapacity))
                    return SingletonContributionStatus
                        .TriggeredAdvancedDeduction;
            }
            return SingletonContributionStatus.Unknown;
        }
    }
}
