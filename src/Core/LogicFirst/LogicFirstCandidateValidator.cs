using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public sealed class LogicFirstCandidateValidation
    {
        public bool Accepted { get; }
        public LogicFirstFailureCode Failure { get; }
        public string Detail { get; }
        public GeneratedLevelData Data { get; }
        public SolutionCountResult ExactCount { get; }
        public HumanSolveResult HumanSolve { get; }
        public RegionLogicAnalysis LogicAnalysis { get; }
        public LevelEvaluation Quality { get; }
        public string Signature { get; }
        public R4ProductionAnalysis R4Analysis { get; }

        public LogicFirstCandidateValidation(
            bool accepted,
            LogicFirstFailureCode failure,
            string detail,
            GeneratedLevelData data = null,
            SolutionCountResult exact = null,
            HumanSolveResult human = null,
            RegionLogicAnalysis analysis = null,
            LevelEvaluation quality = null,
            string signature = null,
            R4ProductionAnalysis r4Analysis = null)
        {
            Accepted = accepted;
            Failure = failure;
            Detail = detail ?? string.Empty;
            Data = data;
            ExactCount = exact;
            HumanSolve = human;
            LogicAnalysis = analysis;
            Quality = quality;
            Signature = signature ?? string.Empty;
            R4Analysis = r4Analysis ?? R4ProductionAnalysis.NotEvaluated;
        }
    }

    public static class LogicFirstCandidateValidator
    {
        public static LogicFirstCandidateValidation Validate(
            int size,
            DifficultyRank target,
            int seed,
            IReadOnlyList<int> regions,
            IReadOnlyList<CellPosition> intendedCats,
            ProtectedLogicCore protectedCore,
            GenerationSolverBudgets budgets,
            float minimumQuality,
            float minimumShape,
            ISet<string> existingSignatures = null,
            int levelIndex = 0,
            LogicBlueprintFamilyDefinition family = null)
        {
            if (size < 4 || target < DifficultyRank.R1 ||
                target > DifficultyRank.R4 || regions == null ||
                intendedCats == null || protectedCore == null ||
                protectedCore.BoardSize != size || !budgets.IsValid)
                return Reject(LogicFirstFailureCode.InvalidRequest,
                    "Invalid LogicFirst validation input.");
            if (!PreservesCore(regions, protectedCore))
                return Reject(LogicFirstFailureCode.LogicCoreFailed,
                    "Candidate changed a protected logic-core owner.");

            var provisional = new GeneratedLevelData(
                new BoardDimensions(size, size), regions, intendedCats, target,
                SdkDifficultyTarget.Easy, seed, target,
                DifficultyMatchMode.Exact, levelIndex: levelIndex);
            var structural = GeneratedLevelValidator.Validate(provisional);
            if (!structural.IsValid)
                return Reject(LogicFirstFailureCode.StructuralInvalid,
                    string.Join(" | ", structural.Errors));

            if (target == DifficultyRank.R4)
            {
                var topology = RegionTopologyMetricsCalculator.Calculate(
                    size, regions);
                var topologyFailure = R4ProductionTopologyPolicy.Validate(
                    size, topology, out var topologyDetail);
                if (topologyFailure != LogicFirstFailureCode.None)
                    return Reject(topologyFailure, topologyDetail);
            }

            var exact = IndependentSolutionCounter.CountUpTo(
                size, regions, budgets.Unique, 64);
            if (exact.Status == SolutionCountStatus.LimitReached)
                return Reject(LogicFirstFailureCode.ExactSolverBudgetExceeded,
                    "Exact uniqueness budget exceeded.", exact: exact);
            if (exact.Status == SolutionCountStatus.NoSolution)
                return Reject(LogicFirstFailureCode.NoSolution,
                    "Candidate has no exact solution.", exact: exact);
            if (exact.Status != SolutionCountStatus.Unique)
                return Reject(LogicFirstFailureCode.NotUnique,
                    $"Candidate has {exact.SolutionCount}+ exact solutions.",
                    exact: exact);
            if (!SameCats(exact.UniqueSolution, intendedCats))
                return Reject(LogicFirstFailureCode.NotUnique,
                    "Unique solution does not match intended cats.",
                    exact: exact);

            // Pristine evaluation: only region topology enters Human Solver.
            var human = HumanDifficultyEvaluator.Evaluate(
                size, regions, budgets.HumanProfile, DifficultyRank.R4);
            RegionLogicAnalysis analysis = null;
            try
            {
                analysis = RegionLogicAnalyzer.Analyze(
                    size, regions, human, target);
            }
            catch (Exception exception)
            {
                return Reject(LogicFirstFailureCode.InfrastructureFailure,
                    exception.Message, exact, human);
            }
            if (human.Status != HumanSolveStatus.Solved)
                return Reject(MapHumanFailure(human.Status),
                    "Dead ambiguity or unsupported pristine solve: " +
                    human.Status, exact, human, analysis);
            if (human.ActualDifficulty < target)
            {
                if (target == DifficultyRank.R4 &&
                    human.ActualDifficulty == DifficultyRank.R3)
                    return Reject(
                        LogicFirstFailureCode.R4DependencyChainInsufficient,
                        BuildR4ChainFailure(human.DependencyAnalysis), exact,
                        human, analysis);
                return Reject(LogicFirstFailureCode.DifficultyTooEasy,
                    $"Lower-tier leak: actual {human.ActualDifficulty}, " +
                    $"target {target}.", exact, human, analysis);
            }
            if (human.ActualDifficulty > target)
                return Reject(LogicFirstFailureCode.DifficultyTooHard,
                    $"Actual {human.ActualDifficulty}, target {target}.",
                    exact, human, analysis);

            if (target == DifficultyRank.R4 &&
                (human.Metrics.AssumptionCount != 0 ||
                 human.Metrics.MaximumAssumptionDepth != 0))
                return Reject(LogicFirstFailureCode.R4AssumptionDetected,
                    $"R4 must use zero assumptions; observed " +
                    $"{human.Metrics.AssumptionCount} assumptions at depth " +
                    $"{human.Metrics.MaximumAssumptionDepth}.", exact,
                    human, analysis);

            var r4Analysis = target == DifficultyRank.R4
                ? R4ProductionAnalyzer.Analyze(size, regions, human, family)
                : R4ProductionAnalysis.NotEvaluated;
            if (target == DifficultyRank.R4 &&
                r4Analysis.Status == R4ProductionQualityStatus.Fail)
                return Reject(MapR4Failure(r4Analysis.FailureReason),
                    r4Analysis.FailureDetail, exact, human, analysis,
                    r4Analysis: r4Analysis);

            var quality = LevelQualityEvaluator.Evaluate(
                size, regions, human, true);
            if (quality.QualityScore < minimumQuality ||
                quality.RegionShapeScore < minimumShape)
                return Reject(LogicFirstFailureCode.QualityBelowMinimum,
                    $"Quality {quality.QualityScore:0.000}; shape " +
                    $"{quality.RegionShapeScore:0.000}.", exact, human,
                    analysis, quality, r4Analysis);
            var signature = ExactDuplicateDetector.BuildCanonicalSignature(
                size, regions, intendedCats);
            if (existingSignatures != null &&
                existingSignatures.Contains(signature))
                return Reject(LogicFirstFailureCode.Duplicate,
                    "Canonical signature already exists.", exact, human,
                    analysis, quality, r4Analysis);

            var data = new GeneratedLevelData(
                new BoardDimensions(size, size), regions, intendedCats,
                human.ActualDifficulty, SdkDifficultyTarget.Easy, seed,
                target, DifficultyMatchMode.Exact, levelIndex: levelIndex);
            return new LogicFirstCandidateValidation(true,
                LogicFirstFailureCode.None, string.Empty, data, exact,
                human, analysis, quality, signature, r4Analysis);
        }

        private static LogicFirstFailureCode MapR4Failure(
            R4ProductionFailureReason reason) => reason switch
        {
            R4ProductionFailureReason.OpeningTooForced =>
                LogicFirstFailureCode.R4OpeningTooForced,
            R4ProductionFailureReason.AdvancedChainTooWeak =>
                LogicFirstFailureCode.R4AdvancedChainTooWeak,
            R4ProductionFailureReason.OneBreakthroughCollapse =>
                LogicFirstFailureCode.R4OneBreakthroughCollapse,
            R4ProductionFailureReason.BlueprintDegenerated =>
                LogicFirstFailureCode.R4BlueprintDegenerated,
            R4ProductionFailureReason.LogicParticipationTooLow =>
                LogicFirstFailureCode.R4LogicParticipationTooLow,
            R4ProductionFailureReason.TopologyQualityFailed =>
                LogicFirstFailureCode.R4TopologyQualityFailed,
            R4ProductionFailureReason.AssumptionDetected =>
                LogicFirstFailureCode.R4AssumptionDetected,
            _ => LogicFirstFailureCode.R4DependencyChainInsufficient
        };

        private static string BuildR4ChainFailure(
            ReasoningDependencyAnalysis analysis)
        {
            var thresholds = HumanDifficultyEvaluationProfile.R4Thresholds;
            analysis ??= ReasoningDependencyAnalysis.Empty;
            return "R4 dependency chain is insufficient: depth " +
                   $"{analysis.MaximumDependencyDepth}/" +
                   $"{thresholds.MinimumDependencyDepth}, dependent advanced " +
                   $"{analysis.DependentAdvancedDeductionCount}/" +
                   $"{thresholds.MinimumDependentAdvancedSteps}, chain " +
                   $"{analysis.CriticalChainLength}/" +
                   $"{thresholds.MinimumCriticalChainLength}, breakthrough " +
                   $"{analysis.HasBreakthrough}.";
        }

        private static LogicFirstFailureCode MapHumanFailure(
            HumanSolveStatus status) => status switch
        {
            HumanSolveStatus.HumanNodeBudgetExceeded or
            HumanSolveStatus.ContradictionBudgetExceeded =>
                LogicFirstFailureCode.HumanSolverBudgetExceeded,
            HumanSolveStatus.StalledByAllowedRules or
            HumanSolveStatus.UnsolvedWithinSupportedRules =>
                LogicFirstFailureCode.HumanRulesStalled,
            _ => LogicFirstFailureCode.InfrastructureFailure
        };

        private static bool PreservesCore(
            IReadOnlyList<int> regions,
            ProtectedLogicCore core)
        {
            if (regions == null || regions.Count !=
                core.BoardSize * core.BoardSize) return false;
            for (var cell = 0; cell < regions.Count; cell++)
                if (!core.AllowsOwner(cell, regions[cell])) return false;
            return true;
        }

        private static bool SameCats(
            IReadOnlyList<CellPosition> left,
            IReadOnlyList<CellPosition> right) =>
            left != null && right != null && left.Count == right.Count &&
            left.OrderBy(value => value.Row).ThenBy(value => value.Col)
                .Select(value => $"{value.Row}:{value.Col}")
                .SequenceEqual(right.OrderBy(value => value.Row)
                    .ThenBy(value => value.Col)
                    .Select(value => $"{value.Row}:{value.Col}"));

        private static LogicFirstCandidateValidation Reject(
            LogicFirstFailureCode failure,
            string detail,
            SolutionCountResult exact = null,
            HumanSolveResult human = null,
            RegionLogicAnalysis analysis = null,
            LevelEvaluation quality = null,
            R4ProductionAnalysis r4Analysis = null) => new(false, failure,
            detail, exact: exact, human: human, analysis: analysis,
            quality: quality, r4Analysis: r4Analysis);
    }
}
