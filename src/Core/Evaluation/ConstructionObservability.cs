using System;

namespace Meowdoku.Generation
{
    public enum ConstructionTargetClassification
    {
        ExactTarget,
        NearTarget,
        TooEasy,
        TooHard,
        Stalled,
        NotEvaluable,
        InfrastructureFailure
    }

    public readonly struct ConstructionTargetDistance
    {
        public ConstructionTargetClassification Classification { get; }
        public int Distance { get; }
        public DifficultyRank? Actual { get; }

        public ConstructionTargetDistance(
            ConstructionTargetClassification classification,
            int distance,
            DifficultyRank? actual)
        {
            Classification = classification;
            Distance = distance;
            Actual = actual;
        }

        public static ConstructionTargetDistance Evaluate(
            GenerationCandidateEvaluation candidate,
            GenerationRequest request)
        {
            if (candidate == null || request == null)
                return new ConstructionTargetDistance(
                    ConstructionTargetClassification.InfrastructureFailure,
                    -1, null);
            if (candidate.ExactCount?.Status != SolutionCountStatus.Unique)
                return new ConstructionTargetDistance(
                    ConstructionTargetClassification.NotEvaluable,
                    (int)request.TargetDifficulty + 1,
                    null);
            return Evaluate(candidate.HumanSolve, request);
        }

        public static ConstructionTargetDistance Evaluate(
            HumanSolveResult solve,
            GenerationRequest request)
        {
            if (solve == null || request == null)
                return new ConstructionTargetDistance(
                    ConstructionTargetClassification.NotEvaluable,
                    request == null ? -1 :
                    (int)request.TargetDifficulty + 1, null);
            if (HumanDifficultyEvaluator.IsInfrastructureFailure(solve.Status))
                return new ConstructionTargetDistance(
                    ConstructionTargetClassification.InfrastructureFailure,
                    -1, null);
            if (solve.Status != HumanSolveStatus.Solved)
                return new ConstructionTargetDistance(
                    ConstructionTargetClassification.Stalled,
                    -1, null);
            var distance = Math.Abs(
                (int)solve.ActualDifficulty -
                (int)request.TargetDifficulty);
            var classification = distance == 0
                ? ConstructionTargetClassification.ExactTarget
                : distance == 1
                    ? ConstructionTargetClassification.NearTarget
                    : solve.ActualDifficulty < request.TargetDifficulty
                        ? ConstructionTargetClassification.TooEasy
                        : ConstructionTargetClassification.TooHard;
            return new ConstructionTargetDistance(
                classification, distance, solve.ActualDifficulty);
        }
    }
}
