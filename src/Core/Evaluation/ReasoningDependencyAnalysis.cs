using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum ReasoningAxis
    {
        Direct,
        Row,
        Column,
        Region,
        Mixed
    }

    [Serializable]
    public readonly struct R4ChainThresholds
    {
        public int MinimumDependencyDepth { get; }
        public int MinimumDependentAdvancedSteps { get; }
        public int MinimumCriticalChainLength { get; }

        public R4ChainThresholds(
            int minimumDependencyDepth,
            int minimumDependentAdvancedSteps,
            int minimumCriticalChainLength)
        {
            MinimumDependencyDepth = Math.Max(1, minimumDependencyDepth);
            MinimumDependentAdvancedSteps = Math.Max(
                2, minimumDependentAdvancedSteps);
            MinimumCriticalChainLength = Math.Max(
                1, minimumCriticalChainLength);
        }

        public static R4ChainThresholds ProductionDefault => new(3, 2, 3);
    }

    public sealed class ReasoningDependencyAnalysis
    {
        public static readonly ReasoningDependencyAnalysis Empty = new(
            Array.Empty<int>(), 0, 0, 0, 0, 0, 0, 0, 0f, false);

        public IReadOnlyList<int> CriticalStepIds { get; }
        public int MaximumDependencyDepth { get; }
        public int DependentAdvancedDeductionCount { get; }
        public int CriticalChainLength => CriticalStepIds.Count;
        public int CrossAxisTransitionCount { get; }
        public int ChainedCapacityCount { get; }
        public int SubsetDependencyCount { get; }
        public int CandidateEliminationsAlongCriticalChain { get; }
        public int PlacementsAlongCriticalChain { get; }
        public float ChainScore { get; }
        public bool HasBreakthrough { get; }

        public ReasoningDependencyAnalysis(
            IReadOnlyList<int> criticalStepIds,
            int maximumDepth,
            int dependentAdvanced,
            int crossAxis,
            int chainedCapacity,
            int subsetDependencies,
            int eliminations,
            int placements,
            float score,
            bool breakthrough)
        {
            CriticalStepIds = criticalStepIds ?? Array.Empty<int>();
            MaximumDependencyDepth = maximumDepth;
            DependentAdvancedDeductionCount = dependentAdvanced;
            CrossAxisTransitionCount = crossAxis;
            ChainedCapacityCount = chainedCapacity;
            SubsetDependencyCount = subsetDependencies;
            CandidateEliminationsAlongCriticalChain = eliminations;
            PlacementsAlongCriticalChain = placements;
            ChainScore = score;
            HasBreakthrough = breakthrough;
        }

        public bool Qualifies(R4ChainThresholds thresholds) =>
            MaximumDependencyDepth >= thresholds.MinimumDependencyDepth &&
            DependentAdvancedDeductionCount >=
            thresholds.MinimumDependentAdvancedSteps &&
            CriticalChainLength >= thresholds.MinimumCriticalChainLength &&
            HasBreakthrough;
    }

    public static class ReasoningDependencyAnalyzer
    {
        public static ReasoningDependencyAnalysis Analyze(
            IReadOnlyList<HumanSolveStep> trace)
        {
            if (trace == null || trace.Count == 0)
                return ReasoningDependencyAnalysis.Empty;

            var ordered = trace.OrderBy(step => step.Index).ToArray();
            var byId = ordered.ToDictionary(step => step.Index);
            var paths = new Dictionary<int, int[]>();
            foreach (var step in ordered)
            {
                var bestParent = step.ParentStepIds
                    .Where(paths.ContainsKey)
                    .Select(id => paths[id])
                    .OrderByDescending(PathValue)
                    .ThenBy(PathSignature, StringComparer.Ordinal)
                    .FirstOrDefault();
                paths[step.Index] = (bestParent ?? Array.Empty<int>())
                    .Concat(new[] { step.Index }).ToArray();
            }

            var critical = paths.Values
                .OrderByDescending(PathValue)
                .ThenBy(PathSignature, StringComparer.Ordinal)
                .FirstOrDefault() ?? Array.Empty<int>();
            var steps = critical.Where(byId.ContainsKey)
                .Select(id => byId[id]).ToArray();
            var advanced = steps.Count(IsAdvanced);
            var dependentAdvanced = advanced >= 2 ? advanced : 0;
            var crossAxis = 0;
            for (var index = 1; index < steps.Length; index++)
                if (IsCrossAxis(steps[index - 1].Axis, steps[index].Axis))
                    crossAxis++;
            var capacity = steps.Count(step =>
                step.Rule == HumanRuleType.MultiUnitCapacity);
            var subset = steps.Count(step =>
                step.Rule == HumanRuleType.UnitSubsetLock &&
                step.ParentStepIds.Count > 0);
            var eliminations = steps.Sum(step => step.CandidateChanges.Count);
            var placements = steps.Count(step => step.IsPlacement);
            var maximumDepth = ordered.Max(step => step.LogicalDependencyDepth);
            var breakthrough = placements > 0 && advanced >= 2;
            var score = maximumDepth * 100f + dependentAdvanced * 60f +
                        crossAxis * 25f + capacity * 20f + subset * 15f +
                        eliminations + placements * 30f;
            return new ReasoningDependencyAnalysis(
                critical, maximumDepth, dependentAdvanced, crossAxis,
                capacity, subset, eliminations, placements, score,
                breakthrough);

            int PathValue(int[] path)
            {
                var pathSteps = path.Where(byId.ContainsKey)
                    .Select(id => byId[id]).ToArray();
                return path.Length * 1000 + pathSteps.Count(IsAdvanced) * 100 +
                       pathSteps.Count(value => value.IsPlacement) * 10 +
                       pathSteps.Sum(value => value.CandidateChanges.Count);
            }

            string PathSignature(int[] path) =>
                string.Join(",", path.Select(value => value.ToString("D6")));
        }

        private static bool IsAdvanced(HumanSolveStep step) =>
            step.RuleTier == DifficultyRank.R2 ||
            step.RuleTier == DifficultyRank.R3;

        private static bool IsCrossAxis(ReasoningAxis left, ReasoningAxis right) =>
            left == ReasoningAxis.Row && right == ReasoningAxis.Column ||
            left == ReasoningAxis.Column && right == ReasoningAxis.Row;
    }
}
