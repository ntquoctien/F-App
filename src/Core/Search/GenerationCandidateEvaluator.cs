using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public sealed class GenerationCandidateEvaluator
    {
        private readonly GenerationRequest request;
        private readonly SdkDifficultyTarget sdkDifficulty;
        private readonly GenerationSolverBudgets budgets;
        private readonly ISet<string> existingSignatures;
        private readonly float minimumQualityScore;
        private readonly float minimumRegionShapeScore;
        private readonly int exactCountDiagnosticCap;

        public GenerationCandidateEvaluator(
            GenerationRequest request,
            SdkDifficultyTarget sdkDifficulty,
            GenerationSolverBudgets budgets,
            ISet<string> existingSignatures,
            float minimumQualityScore,
            float minimumRegionShapeScore,
            int exactCountDiagnosticCap = 64)
        {
            this.request = request;
            this.sdkDifficulty = sdkDifficulty;
            this.budgets = budgets;
            this.existingSignatures = existingSignatures;
            this.minimumQualityScore = minimumQualityScore;
            this.minimumRegionShapeScore = minimumRegionShapeScore;
            this.exactCountDiagnosticCap = exactCountDiagnosticCap;
        }

        public GenerationCandidateEvaluation Evaluate(
            IReadOnlyList<int> regionIds,
            IReadOnlyList<CellPosition> cats,
            int seed)
        {
            var provisional = new GeneratedLevelData(
                new BoardDimensions(request.BoardSize, request.BoardSize),
                regionIds,
                cats,
                request.TargetDifficulty,
                sdkDifficulty,
                seed,
                request.TargetDifficulty,
                request.DifficultyMatchMode,
                request.MinimumDifficulty,
                request.MaximumDifficulty,
                request.LevelIndex);

            var validation = GeneratedLevelValidator.Validate(provisional);
            if (!validation.IsValid)
                return Reject(
                    GenerationFailureCode.StructuralInvalid,
                    string.Join(" | ", validation.Errors));

            // A bounded diagnostic count supplies witnesses and a useful
            // distance-to-unique signal. Uniqueness itself remains exact:
            // only count == 1 is accepted.
            var unique = IndependentSolutionCounter.CountUpTo(
                request.BoardSize,
                regionIds,
                budgets.Unique,
                exactCountDiagnosticCap);
            if (unique.Status == SolutionCountStatus.LimitReached)
                return Reject(
                    GenerationFailureCode.ExactSolverBudgetExceeded,
                    "Independent exact solver exceeded its node budget.",
                    exactCount: unique);
            if (unique.Status != SolutionCountStatus.Unique)
                return Reject(
                    GenerationFailureCode.NotUnique,
                    $"Found {unique.SolutionCount}" +
                    (unique.ReachedSolutionCap ? "+" : string.Empty) +
                    $" solutions (bounded at {exactCountDiagnosticCap}).",
                    exactCount: unique);
            if (!Matches(unique.UniqueSolution, cats))
                return Reject(
                    GenerationFailureCode.SolutionMismatch,
                    exactCount: unique);

            var human = HumanDifficultyEvaluator.Evaluate(
                request.BoardSize,
                regionIds,
                budgets.HumanProfile,
                DifficultyRank.R5);
            if (human.Status != HumanSolveStatus.Solved)
                return Reject(
                    MapHumanFailure(human.Status),
                    human.FailureDetail,
                    human,
                    exactCount: unique);

            if (!DifficultyMatchPolicy.IsMatch(
                    human.ActualDifficulty,
                    request.TargetDifficulty,
                    request.DifficultyMatchMode,
                    request.MinimumDifficulty,
                    request.MaximumDifficulty))
                return Reject(
                    DifficultyMismatchReason(
                        human.ActualDifficulty, request),
                    $"Actual {human.ActualDifficulty}; target " +
                    $"{request.TargetDifficulty}; match " +
                    request.DifficultyMatchMode,
                    human,
                    exactCount: unique);

            var data = new GeneratedLevelData(
                new BoardDimensions(request.BoardSize, request.BoardSize),
                regionIds,
                cats,
                human.ActualDifficulty,
                sdkDifficulty,
                seed,
                request.TargetDifficulty,
                request.DifficultyMatchMode,
                request.MinimumDifficulty,
                request.MaximumDifficulty,
                request.LevelIndex);
            var quality = LevelQualityEvaluator.Evaluate(
                request.BoardSize, regionIds, human, true);
            if (quality.QualityScore < minimumQualityScore)
                return Reject(
                    GenerationFailureCode.QualityBelowMinimum,
                    $"Quality {quality.QualityScore:0.000} < " +
                    $"{minimumQualityScore:0.000}",
                    human,
                    quality,
                    unique);
            if (quality.RegionShapeScore < minimumRegionShapeScore)
                return Reject(
                    GenerationFailureCode.RegionShapeBelowMinimum,
                    $"Region shape {quality.RegionShapeScore:0.000} < " +
                    $"{minimumRegionShapeScore:0.000}",
                    human,
                    quality,
                    unique);

            var signature = ExactDuplicateDetector.BuildCanonicalSignature(
                request.BoardSize, regionIds, cats);
            if (existingSignatures != null &&
                existingSignatures.Contains(signature))
                return Reject(
                    GenerationFailureCode.Duplicate,
                    null,
                    human,
                    quality,
                    unique);

            return new GenerationCandidateEvaluation(
                true,
                data,
                human,
                signature,
                quality,
                GenerationFailureCode.None,
                exactCount: unique);
        }

        private static GenerationCandidateEvaluation Reject(
            GenerationFailureCode failure,
            string detail = null,
            HumanSolveResult human = null,
            LevelEvaluation evaluation = null,
            SolutionCountResult exactCount = null) =>
            new(
                false,
                null,
                human,
                null,
                evaluation,
                failure,
                detail,
                exactCount);

        private static GenerationFailureCode MapHumanFailure(
            HumanSolveStatus status) =>
            status switch
            {
                HumanSolveStatus.StalledByAllowedRules =>
                    GenerationFailureCode.HumanRulesStalled,
                HumanSolveStatus.UnsolvedWithinSupportedRules =>
                    GenerationFailureCode.UnsolvedWithinSupportedRules,
                HumanSolveStatus.HumanNodeBudgetExceeded =>
                    GenerationFailureCode.HumanNodeBudgetExceeded,
                HumanSolveStatus.ContradictionBudgetExceeded =>
                    GenerationFailureCode.ContradictionBudgetExceeded,
                HumanSolveStatus.InvalidState or
                HumanSolveStatus.ContradictionDetected =>
                    GenerationFailureCode.HumanInvalidState,
                HumanSolveStatus.CycleDetected =>
                    GenerationFailureCode.HumanCycleDetected,
                _ => GenerationFailureCode.HumanInternalError
            };

        private static GenerationFailureCode DifficultyMismatchReason(
            DifficultyRank actual,
            GenerationRequest source)
        {
            if (source.DifficultyMatchMode == DifficultyMatchMode.Range)
                return actual < source.MinimumDifficulty
                    ? GenerationFailureCode.DifficultyTooEasy
                    : actual > source.MaximumDifficulty
                        ? GenerationFailureCode.DifficultyTooHard
                        : GenerationFailureCode.DifficultyOutOfRange;
            return actual < source.TargetDifficulty
                ? GenerationFailureCode.DifficultyTooEasy
                : GenerationFailureCode.DifficultyTooHard;
        }

        private static bool Matches(
            IReadOnlyList<CellPosition> left,
            IReadOnlyList<CellPosition> right)
        {
            if (left == null || right == null || left.Count != right.Count)
                return false;
            for (var i = 0; i < left.Count; i++)
            {
                var found = false;
                for (var j = 0; j < right.Count; j++)
                    if (left[i].Row == right[j].Row &&
                        left[i].Col == right[j].Col)
                    {
                        found = true;
                        break;
                    }
                if (!found) return false;
            }
            return true;
        }
    }
}
