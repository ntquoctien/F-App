using System;
using System.Linq;

namespace Meowdoku.Generation
{
    public readonly struct DifficultySearchProximity
        : IComparable<DifficultySearchProximity>
    {
        public int TierDistance { get; }
        public int DirectionalComplexity { get; }
        public int FirstContradictionIndex { get; }
        public int ContradictionBranches { get; }
        public int Assumptions { get; }
        public int SolveSteps { get; }

        public DifficultySearchProximity(
            int tierDistance,
            int directionalComplexity,
            int firstContradictionIndex,
            int contradictionBranches,
            int assumptions,
            int solveSteps)
        {
            TierDistance = tierDistance;
            DirectionalComplexity = directionalComplexity;
            FirstContradictionIndex = firstContradictionIndex;
            ContradictionBranches = contradictionBranches;
            Assumptions = assumptions;
            SolveSteps = solveSteps;
        }

        // Smaller is closer. Complexity fields are negated by the factory
        // when increasing difficulty is desired.
        public int CompareTo(DifficultySearchProximity other)
        {
            var result = TierDistance.CompareTo(other.TierDistance);
            if (result != 0) return result;
            result = DirectionalComplexity.CompareTo(
                other.DirectionalComplexity);
            if (result != 0) return result;
            result = FirstContradictionIndex.CompareTo(
                other.FirstContradictionIndex);
            if (result != 0) return result;
            result = ContradictionBranches.CompareTo(
                other.ContradictionBranches);
            if (result != 0) return result;
            result = Assumptions.CompareTo(other.Assumptions);
            if (result != 0) return result;
            return SolveSteps.CompareTo(other.SolveSteps);
        }
    }

    public static class DifficultySearchProximityEvaluator
    {
        public static DifficultySearchProximity Evaluate(
            HumanSolveResult solve,
            GenerationRequest request)
        {
            if (solve?.Status != HumanSolveStatus.Solved || request == null)
                return new DifficultySearchProximity(
                    int.MaxValue, int.MaxValue, int.MaxValue,
                    int.MaxValue, int.MaxValue, int.MaxValue);
            var target = TargetBoundary(solve.ActualDifficulty, request);
            var distance = Math.Abs((int)target -
                                    (int)solve.ActualDifficulty);
            var harder = solve.ActualDifficulty < target;
            var direction = harder ? -1 : 1;
            var chain = solve.DependencyAnalysis;
            var firstCritical = chain.CriticalStepIds
                .DefaultIfEmpty(-1)
                .First();
            return new DifficultySearchProximity(
                distance,
                direction * (int)chain.ChainScore,
                direction * firstCritical,
                direction * chain.DependentAdvancedDeductionCount,
                direction * chain.CrossAxisTransitionCount,
                direction * solve.Trace.Count);
        }

        public static bool IsImprovement(
            HumanSolveResult before,
            HumanSolveResult after,
            GenerationRequest request) =>
            Evaluate(after, request).CompareTo(
                Evaluate(before, request)) < 0;

        private static DifficultyRank TargetBoundary(
            DifficultyRank actual,
            GenerationRequest request)
        {
            if (request.DifficultyMatchMode != DifficultyMatchMode.Range)
                return request.TargetDifficulty;
            if (actual < request.MinimumDifficulty)
                return request.MinimumDifficulty;
            if (actual > request.MaximumDifficulty)
                return request.MaximumDifficulty;
            return actual;
        }
    }
}
