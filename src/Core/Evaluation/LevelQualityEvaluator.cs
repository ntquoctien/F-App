using System;
using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public sealed class LevelEvaluation
    {
        public DifficultyRank ActualDifficulty { get; }
        public float DifficultyScore { get; }
        public float QualityScore { get; }
        public float RegionShapeScore { get; }
        public float DiversityScore { get; }
        public int ReasoningStepCount { get; }
        public int MaxReasoningDepth { get; }
        public int ContradictionStepCount { get; }
        public int InitialCandidateCount { get; }
        public int InitialForcedMoveCount { get; }
        public int RegionLockCount { get; }
        public bool SolvableByHumanRules { get; }
        public bool HasUniqueSolution { get; }
        public RegionTopologyMetrics RegionTopology { get; }
        public SingletonContributionStatus SingletonContribution { get; }

        public LevelEvaluation(
            DifficultyRank actualDifficulty, float difficultyScore, float qualityScore,
            float regionShapeScore, float diversityScore, int reasoningSteps,
            int maxDepth, int contradictionSteps, int initialCandidateCount,
            int initialForcedMoves, int regionLockCount, bool humanSolvable,
            bool unique, RegionTopologyMetrics regionTopology = null,
            SingletonContributionStatus singletonContribution =
                SingletonContributionStatus.NotApplicable)
        {
            ActualDifficulty = actualDifficulty;
            DifficultyScore = difficultyScore;
            QualityScore = qualityScore;
            RegionShapeScore = regionShapeScore;
            DiversityScore = diversityScore;
            ReasoningStepCount = reasoningSteps;
            MaxReasoningDepth = maxDepth;
            ContradictionStepCount = contradictionSteps;
            InitialCandidateCount = initialCandidateCount;
            InitialForcedMoveCount = initialForcedMoves;
            RegionLockCount = regionLockCount;
            SolvableByHumanRules = humanSolvable;
            HasUniqueSolution = unique;
            RegionTopology = regionTopology ?? RegionTopologyMetrics.Invalid;
            SingletonContribution = singletonContribution;
        }
    }

    public static class LevelQualityEvaluator
    {
        public static LevelEvaluation Evaluate(
            int size,
            IReadOnlyList<int> regionIds,
            HumanSolveResult human,
            bool unique)
        {
            var shape = CalculateShapeScore(size, regionIds);
            var topology = RegionTopologyMetricsCalculator.Calculate(
                size, regionIds);
            var contradiction = 0;
            var maxDepth = 0;
            var lockSteps = 0;
            var initialForced = 0;
            var stillInitial = true;
            if (human != null)
            {
                for (var i = 0; i < human.Trace.Count; i++)
                {
                    var step = human.Trace[i];
                    if (step.Rule == HumanRuleType.BoundedContradiction) contradiction++;
                    if (step.Rule == HumanRuleType.RegionLineLock ||
                        step.Rule == HumanRuleType.LineRegionLock)
                    {
                        lockSteps++;
                        stillInitial = false;
                    }
                    if (step.Rule == HumanRuleType.UnitSubsetLock ||
                        step.Rule == HumanRuleType.MultiUnitCapacity)
                        stillInitial = false;
                    if (step.Rule == HumanRuleType.BoundedContradiction) stillInitial = false;
                    if (stillInitial && step.IsPlacement) initialForced++;
                    if (step.LogicalDependencyDepth > maxDepth)
                        maxDepth = step.LogicalDependencyDepth;
                }
            }
            var humanSolved = human != null && human.Status == HumanSolveStatus.Solved;
            var difficultyScore = human?.DifficultyScore ?? 0f;
            var chain = human?.DependencyAnalysis ??
                        ReasoningDependencyAnalysis.Empty;
            // Mono evaluates the expression stack with double intermediates,
            // rounding at float stores/call boundaries. Make those boundaries
            // explicit so CoreCLR preserves the existing Unity score bits.
            var diversity = MathfClamp01((float)(((double)shape * 0.6f) +
                (double)Math.Min(1f, lockSteps / 3f) * 0.2f +
                (double)Math.Min(1f, chain.CrossAxisTransitionCount / 2f) * 0.2f));
            var quality = MathfClamp01((float)(
                (double)shape * 0.4f +
                (humanSolved ? 0.25f : 0f) +
                (unique ? 0.25f : 0f) +
                (double)diversity * 0.1f -
                (double)Math.Max(0, contradiction - 3) * 0.03f));
            return new LevelEvaluation(
                human == null ? DifficultyRank.R1 : human.ActualDifficulty,
                difficultyScore, quality, shape, diversity,
                human?.Trace.Count ?? 0, maxDepth, contradiction, size * size,
                initialForced, lockSteps, humanSolved, unique, topology,
                R4SingletonContributionAnalyzer.Analyze(regionIds, human));
        }

        private static float CalculateShapeScore(int size, IReadOnlyList<int> regionIds)
        {
            if (size <= 0 || regionIds == null || regionIds.Count != size * size) return 0f;
            var ids = new List<int>();
            var counts = new List<int>();
            for (var i = 0; i < regionIds.Count; i++)
            {
                var index = ids.IndexOf(regionIds[i]);
                if (index < 0) { ids.Add(regionIds[i]); counts.Add(1); }
                else counts[index]++;
            }
            if (ids.Count != size) return 0f;
            var ideal = (float)size;
            var deviation = 0f;
            for (var i = 0; i < counts.Count; i++)
                deviation = (float)(deviation + Math.Abs(counts[i] - ideal) / (double)ideal);
            deviation /= counts.Count;

            var boundary = 0;
            for (var row = 0; row < size; row++)
            for (var col = 0; col < size; col++)
            {
                var cell = row * size + col;
                if (row + 1 < size && regionIds[cell] != regionIds[cell + size]) boundary++;
                if (col + 1 < size && regionIds[cell] != regionIds[cell + 1]) boundary++;
            }
            var boundaryRatio = boundary / (float)(2 * size * (size - 1));
            return MathfClamp01((float)(1f - (double)deviation * 0.6f -
                (double)Math.Max(0f, boundaryRatio - 0.65f) * 0.4f));
        }

        private static float MathfClamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }

    public static class SimilarityScorer
    {
        public static float Score(int size, IReadOnlyList<int> left, IReadOnlyList<int> right)
        {
            if (size <= 0 || left == null || right == null || left.Count != size * size || right.Count != size * size)
                return 0f;
            var leftSizes = SortedRegionSizes(left);
            var rightSizes = SortedRegionSizes(right);
            if (leftSizes.Count != rightSizes.Count) return 0f;
            var difference = 0f;
            for (var i = 0; i < leftSizes.Count; i++)
                difference += Math.Abs(leftSizes[i] - rightSizes[i]) / (float)(size * size);
            var leftBoundary = BoundaryCount(size, left);
            var rightBoundary = BoundaryCount(size, right);
            difference += Math.Abs(leftBoundary - rightBoundary) / (float)(2 * size * (size - 1));
            return MathfClamp01(1f - difference * 0.5f);
        }

        private static List<int> SortedRegionSizes(IReadOnlyList<int> regions)
        {
            var ids = new List<int>();
            var counts = new List<int>();
            for (var i = 0; i < regions.Count; i++)
            {
                var index = ids.IndexOf(regions[i]);
                if (index < 0) { ids.Add(regions[i]); counts.Add(1); }
                else counts[index]++;
            }
            counts.Sort();
            return counts;
        }

        private static int BoundaryCount(int size, IReadOnlyList<int> regions)
        {
            var count = 0;
            for (var row = 0; row < size; row++)
            for (var col = 0; col < size; col++)
            {
                var cell = row * size + col;
                if (row + 1 < size && regions[cell] != regions[cell + size]) count++;
                if (col + 1 < size && regions[cell] != regions[cell + 1]) count++;
            }
            return count;
        }

        private static float MathfClamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}
