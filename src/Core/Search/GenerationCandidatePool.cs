using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public sealed class GenerationCandidatePool
    {
        private sealed class Entry
        {
            public int[] Regions;
            public GenerationCandidateEvaluation Evaluation;
            public int Order;
            public int Distance;
            public int SolutionCount;
        }

        private readonly int capacity;
        private readonly GenerationRequest request;
        private readonly List<Entry> entries = new();
        private int nextOrder;

        public GenerationCandidatePool(int capacity, GenerationRequest request)
        {
            this.capacity = capacity;
            this.request = request;
        }

        public GenerationCandidateEvaluation Best => entries.Count == 0
            ? null
            : entries[0].Evaluation;

        public string BestDescription
        {
            get
            {
                var best = Best;
                if (best == null) return "None";
                if (best.ExactCount?.Status == SolutionCountStatus.Unique)
                    return best.HumanSolve?.Status == HumanSolveStatus.Solved
                        ? $"Unique {best.HumanSolve.ActualDifficulty}"
                        : "Unique";
                return best.ExactCount?.Status == SolutionCountStatus.Multiple
                    ? $"Multiple {best.ExactCount.SolutionCount}" : best.Failure.ToString();
            }
        }

        public void Add(
            IReadOnlyList<int> regions,
            GenerationCandidateEvaluation evaluation)
        {
            if (regions == null || evaluation?.ExactCount == null) return;
            entries.Add(new Entry
            {
                Regions = regions.ToArray(),
                Evaluation = evaluation,
                Order = nextOrder++,
                Distance = DifficultyDistance(evaluation),
                SolutionCount = evaluation.ExactCount.Status ==
                                SolutionCountStatus.Unique
                    ? 1
                    : evaluation.ExactCount.SolutionCount
            });
            entries.Sort(Compare);
            if (entries.Count > capacity)
                entries.RemoveRange(capacity, entries.Count - capacity);
        }

        private int Compare(Entry left, Entry right)
        {
            var leftUnique = left.SolutionCount == 1;
            var rightUnique = right.SolutionCount == 1;
            if (leftUnique != rightUnique) return leftUnique ? -1 : 1;
            if (leftUnique)
            {
                var distance = left.Distance.CompareTo(right.Distance);
                if (distance != 0) return distance;
                var proximity = DifficultySearchProximityEvaluator.Evaluate(
                        left.Evaluation.HumanSolve, request)
                    .CompareTo(DifficultySearchProximityEvaluator.Evaluate(
                        right.Evaluation.HumanSolve, request));
                if (proximity != 0) return proximity;
            }
            else
            {
                var count = left.SolutionCount.CompareTo(right.SolutionCount);
                if (count != 0) return count;
            }
            return left.Order.CompareTo(right.Order);
        }

        private int DifficultyDistance(GenerationCandidateEvaluation value)
        {
            if (value.HumanSolve?.Status != HumanSolveStatus.Solved)
                return int.MaxValue;
            var actual = value.HumanSolve.ActualDifficulty;
            if (request.DifficultyMatchMode == DifficultyMatchMode.Range)
            {
                if (actual < request.MinimumDifficulty)
                    return (int)request.MinimumDifficulty - (int)actual;
                if (actual > request.MaximumDifficulty)
                    return (int)actual - (int)request.MaximumDifficulty;
                return 0;
            }
            if (request.DifficultyMatchMode == DifficultyMatchMode.AtMost &&
                actual <= request.TargetDifficulty)
                return 0;
            return System.Math.Abs(
                (int)actual - (int)request.TargetDifficulty);
        }
    }
}
