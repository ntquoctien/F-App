using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Meowdoku.Generation
{
    // Values 0..4 are retained for existing serialized metadata.
    public enum HumanRuleType
    {
        RowSingle = 0,
        ColumnSingle = 1,
        RegionSingle = 2,
        RegionLineLock = 3,
        BoundedContradiction = 4,
        LineRegionLock = 5,
        UnitSubsetLock = 6,
        MultiUnitCapacity = 7
    }

    public enum HumanSolveStatus
    {
        Solved,
        StalledByAllowedRules,
        ContradictionDetected,
        InvalidState,
        HumanNodeBudgetExceeded,
        ContradictionBudgetExceeded,
        CycleDetected,
        UnsolvedWithinSupportedRules,
        InternalError
    }

    public enum DifficultyMatchMode { Exact, AtMost, Range }

    public static class HumanDifficultyEvaluationProfile
    {
        public const int CurrentVersion = 3;
        public static R4ChainThresholds R4Thresholds =>
            R4ChainThresholds.ProductionDefault;
    }

    public sealed class CandidateChange
    {
        public CellPosition Cell { get; }
        public bool IsCandidate { get; }
        public CandidateChange(CellPosition cell, bool isCandidate)
        {
            Cell = cell;
            IsCandidate = isCandidate;
        }
    }

    public sealed class HumanSolverMetrics
    {
        public int DeterministicStepCount { get; internal set; }
        public int CandidateEliminationCount { get; internal set; }
        public int UnitScanCount { get; internal set; }
        public int PropagationNodeCount { get; internal set; }
        public int AssumptionCount { get; internal set; }
        public int MaximumAssumptionDepth { get; internal set; }
        public int ContradictionBranchCount { get; internal set; }
        public int VisitedStateCount { get; internal set; }
        public long ElapsedMilliseconds { get; internal set; }

        public HumanSolverMetrics Clone() => (HumanSolverMetrics)MemberwiseClone();
    }

    [Serializable]
    public struct HumanSolverBudgetProfile
    {
        public int deterministicNodeBudget;
        public int contradictionNodeBudget;
        public int visitedStateBudget;
        public int maxAssumptionBranches;
        public int maxAssumptionDepth;

        public HumanSolverBudgetProfile(
            int deterministicNodes,
            int contradictionNodes,
            int visitedStates,
            int assumptionBranches,
            int assumptionDepth)
        {
            deterministicNodeBudget = deterministicNodes;
            contradictionNodeBudget = contradictionNodes;
            visitedStateBudget = visitedStates;
            maxAssumptionBranches = assumptionBranches;
            maxAssumptionDepth = assumptionDepth;
        }

        public bool IsValid =>
            deterministicNodeBudget > 0 &&
            contradictionNodeBudget > 0 &&
            visitedStateBudget > 0 &&
            maxAssumptionBranches > 0 &&
            maxAssumptionDepth >= 0;

        public HumanSolverBudgetProfile ForTier(DifficultyRank tier)
        {
            var copy = this;
            copy.maxAssumptionDepth = tier >= DifficultyRank.R5
                ? Math.Min(2, maxAssumptionDepth)
                : 0;
            return copy;
        }

        public static HumanSolverBudgetProfile FromLegacy(
            SolverLimits limits,
            DifficultyRank tier)
        {
            var nodes = Math.Max(1, limits.maxNodes);
            return new HumanSolverBudgetProfile(
                nodes,
                nodes,
                nodes,
                Math.Max(16, limits.maxDepth * limits.maxDepth * 2),
                tier >= DifficultyRank.R5 ? 2 : 0);
        }
    }

    public sealed class HumanSolveStep
    {
        public int Index { get; }
        public HumanRuleType Rule { get; }
        public DifficultyRank RuleTier { get; }
        public CellPosition Target { get; }
        public int Region { get; }
        public int Depth => AssumptionDepth;
        public int AssumptionDepth { get; }
        public bool IsPlacement { get; }
        public int Row => Target.Row;
        public int Column => Target.Col;
        public IReadOnlyList<CellPosition> RelatedCells => SourceCells;
        public IReadOnlyList<CellPosition> SourceCells { get; }
        public IReadOnlyList<CellPosition> AffectedCells { get; }
        public IReadOnlyList<CandidateChange> CandidateChanges { get; }
        public string ExplanationKey { get; }
        public HumanSolverMetrics MetricsAfterStep { get; }
        public int OpenCandidatesBefore { get; }
        public int OpenCandidatesAfter { get; }
        public IReadOnlyList<int> ParentStepIds { get; }
        public IReadOnlyList<string> CreatedConstraints { get; }
        public ReasoningAxis Axis { get; }
        public int LogicalDependencyDepth { get; }

        public HumanSolveStep(
            HumanRuleType rule,
            CellPosition target,
            int region,
            int depth,
            bool isPlacement,
            IReadOnlyList<CellPosition> relatedCells = null)
            : this(
                0, rule, TierForRule(rule, depth), target, region, depth,
                isPlacement, relatedCells, relatedCells, null,
                $"human.{rule}", null, -1, -1, null, null,
                ReasoningAxis.Direct, 1)
        {
        }

        public HumanSolveStep(
            int index,
            HumanRuleType rule,
            DifficultyRank ruleTier,
            CellPosition target,
            int region,
            int assumptionDepth,
            bool isPlacement,
            IReadOnlyList<CellPosition> sourceCells,
            IReadOnlyList<CellPosition> affectedCells,
            IReadOnlyList<CandidateChange> candidateChanges,
            string explanationKey,
            HumanSolverMetrics metrics,
            int openCandidatesBefore = -1,
            int openCandidatesAfter = -1,
            IReadOnlyList<int> parentStepIds = null,
            IReadOnlyList<string> createdConstraints = null,
            ReasoningAxis axis = ReasoningAxis.Direct,
            int logicalDependencyDepth = 1)
        {
            Index = index;
            Rule = rule;
            RuleTier = ruleTier;
            Target = target;
            Region = region;
            AssumptionDepth = assumptionDepth;
            IsPlacement = isPlacement;
            SourceCells = sourceCells ?? Array.Empty<CellPosition>();
            AffectedCells = affectedCells ?? Array.Empty<CellPosition>();
            CandidateChanges = candidateChanges ?? Array.Empty<CandidateChange>();
            ExplanationKey = explanationKey ?? string.Empty;
            MetricsAfterStep = metrics?.Clone() ?? new HumanSolverMetrics();
            OpenCandidatesBefore = openCandidatesBefore;
            OpenCandidatesAfter = openCandidatesAfter;
            ParentStepIds = (parentStepIds ?? Array.Empty<int>())
                .Distinct().OrderBy(value => value).ToArray();
            CreatedConstraints = (createdConstraints ?? Array.Empty<string>())
                .Distinct().OrderBy(value => value, StringComparer.Ordinal)
                .ToArray();
            Axis = axis;
            LogicalDependencyDepth = Math.Max(1, logicalDependencyDepth);
        }

        public static DifficultyRank TierForRule(
            HumanRuleType rule,
            int depth = 0) =>
            rule == HumanRuleType.RegionLineLock ||
            rule == HumanRuleType.LineRegionLock
                ? DifficultyRank.R2
                : rule == HumanRuleType.UnitSubsetLock ||
                  rule == HumanRuleType.MultiUnitCapacity
                    ? DifficultyRank.R3
                    : rule == HumanRuleType.BoundedContradiction
                        ? DifficultyRank.R5
                        : DifficultyRank.R1;
    }

    public sealed class HumanSolveResult
    {
        public HumanSolveStatus Status { get; }
        public IReadOnlyList<HumanSolveStep> Trace { get; }
        public DifficultyRank ActualDifficulty { get; }
        public float DifficultyScore { get; }
        public HumanSolverMetrics Metrics { get; }
        public HumanSolverObservability Observability { get; }
        public ReasoningDependencyAnalysis DependencyAnalysis { get; }
        public string FailureDetail { get; }
        public HumanRuleType? HardestRequiredRule =>
            Trace.Count == 0 ? null : Trace
                .OrderByDescending(step => step.RuleTier)
                .ThenByDescending(step => step.AssumptionDepth)
                .First().Rule;

        public HumanSolveResult(
            HumanSolveStatus status,
            IReadOnlyList<HumanSolveStep> trace,
            DifficultyRank actualDifficulty,
            HumanSolverMetrics metrics = null,
            string failureDetail = null,
            float difficultyScore = 0f,
            HumanSolverObservability observability = null,
            ReasoningDependencyAnalysis dependencyAnalysis = null)
        {
            Status = status;
            Trace = trace ?? Array.Empty<HumanSolveStep>();
            ActualDifficulty = actualDifficulty;
            Metrics = metrics ?? new HumanSolverMetrics();
            FailureDetail = failureDetail ?? string.Empty;
            DifficultyScore = difficultyScore;
            Observability = observability;
            DependencyAnalysis = dependencyAnalysis ??
                                 ReasoningDependencyAnalyzer.Analyze(Trace);
        }
    }

    public static class DifficultyMatchPolicy
    {
        public static bool IsMatch(
            DifficultyRank actual,
            DifficultyRank target,
            DifficultyMatchMode mode,
            DifficultyRank minimum,
            DifficultyRank maximum) =>
            mode == DifficultyMatchMode.AtMost
                ? actual <= target
                : mode == DifficultyMatchMode.Range
                    ? actual >= minimum && actual <= maximum
                    : actual == target;
    }

    public static class HumanDifficultyEvaluator
    {
        public static HumanSolveResult Evaluate(
            int size,
            IReadOnlyList<int> regionIds,
            HumanSolverBudgetProfile budget,
            DifficultyRank maximumTier = DifficultyRank.R5) => Evaluate(
                size, regionIds, budget, maximumTier,
                HumanDifficultyEvaluationProfile.R4Thresholds);

        public static HumanSolveResult Evaluate(
            int size,
            IReadOnlyList<int> regionIds,
            HumanSolverBudgetProfile budget,
            DifficultyRank maximumTier,
            R4ChainThresholds r4Thresholds)
        {
            HumanSolveResult last = null;
            var deterministicCeiling = maximumTier < DifficultyRank.R3
                ? maximumTier
                : DifficultyRank.R3;
            for (var raw = (int)DifficultyRank.R1;
                 raw <= (int)deterministicCeiling;
                 raw++)
            {
                var tier = (DifficultyRank)raw;
                var result = HumanLogicSolver.SolveAtTier(
                    size, regionIds, tier, budget.ForTier(tier));
                if (result.Status == HumanSolveStatus.Solved)
                {
                    var analysis = result.DependencyAnalysis;
                    var actual = ClassifyDeterministicTrace(
                        tier, maximumTier, analysis, r4Thresholds);
                    return new HumanSolveResult(
                        result.Status, result.Trace, actual, result.Metrics,
                        result.FailureDetail,
                        CalculateScore(actual, result.Metrics, result.Trace,
                            analysis),
                        result.Observability, analysis);
                }
                if (IsInfrastructureFailure(result.Status))
                    return result;
                last = result;
            }

            // Contradiction is no longer a production R4 technique. It is
            // retained only behind the R5 ceiling for future/internal use.
            if (maximumTier >= DifficultyRank.R5)
            {
                var result = HumanLogicSolver.SolveAtTier(
                    size, regionIds, DifficultyRank.R5,
                    budget.ForTier(DifficultyRank.R5));
                if (result.Status == HumanSolveStatus.Solved)
                    return new HumanSolveResult(
                        result.Status, result.Trace, DifficultyRank.R5,
                        result.Metrics, result.FailureDetail,
                        CalculateScore(DifficultyRank.R5, result.Metrics,
                            result.Trace, result.DependencyAnalysis),
                        result.Observability, result.DependencyAnalysis);
                if (IsInfrastructureFailure(result.Status)) return result;
                last = result;
            }
            return new HumanSolveResult(
                HumanSolveStatus.UnsolvedWithinSupportedRules,
                last?.Trace,
                maximumTier,
                last?.Metrics,
                "No tier up to the configured maximum solved the board.",
                0f,
                last?.Observability);
        }

        public static bool IsInfrastructureFailure(HumanSolveStatus status) =>
            status == HumanSolveStatus.InvalidState ||
            status == HumanSolveStatus.HumanNodeBudgetExceeded ||
            status == HumanSolveStatus.ContradictionBudgetExceeded ||
            status == HumanSolveStatus.CycleDetected ||
            status == HumanSolveStatus.InternalError;

        public static DifficultyRank ClassifyDeterministicTrace(
            DifficultyRank lowestRuleTier,
            DifficultyRank maximumTier,
            ReasoningDependencyAnalysis analysis,
            R4ChainThresholds thresholds)
        {
            if (lowestRuleTier != DifficultyRank.R3 ||
                maximumTier < DifficultyRank.R4 || analysis == null)
                return lowestRuleTier;
            return analysis.Qualifies(thresholds)
                ? DifficultyRank.R4
                : DifficultyRank.R3;
        }

        private static float CalculateScore(
            DifficultyRank tier,
            HumanSolverMetrics metrics,
            IReadOnlyList<HumanSolveStep> trace,
            ReasoningDependencyAnalysis dependency)
        {
            var locks = trace.Count(step =>
                step.Rule == HumanRuleType.RegionLineLock ||
                step.Rule == HumanRuleType.LineRegionLock);
            var groups = trace.Count(step =>
                step.Rule == HumanRuleType.UnitSubsetLock ||
                step.Rule == HumanRuleType.MultiUnitCapacity);
            return (int)tier * 100f +
                   metrics.DeterministicStepCount * 1.5f +
                   metrics.CandidateEliminationCount * 0.25f +
                   locks * 8f +
                   groups * 15f +
                   metrics.AssumptionCount * 25f +
                   metrics.MaximumAssumptionDepth * 50f +
                   (tier == DifficultyRank.R4
                       ? dependency?.ChainScore ?? 0f
                       : 0f);
        }
    }

    public static class HumanLogicSolver
    {
        public static HumanSolveResult Solve(
            int size,
            IReadOnlyList<int> sourceRegionIds,
            DifficultyRank ruleCeiling,
            SolverLimits limits) =>
            HumanDifficultyEvaluator.Evaluate(
                size,
                sourceRegionIds,
                HumanSolverBudgetProfile.FromLegacy(limits, ruleCeiling),
                ruleCeiling);

        public static HumanSolveResult SolveAtTier(
            int size,
            IReadOnlyList<int> sourceRegionIds,
            DifficultyRank tier,
            HumanSolverBudgetProfile budget)
        {
            var watch = Stopwatch.StartNew();
            var trace = new List<HumanSolveStep>();
            traceDepths = new Dictionary<int, int>();
            var metrics = new HumanSolverMetrics();
            HumanObservationCollector observer = null;
            try
            {
                var state = SolverState.Create(size, sourceRegionIds);
                if (state == null || !budget.IsValid)
                    return Finish(
                        HumanSolveStatus.InvalidState,
                        "Invalid board, regions or budget.");
                observer = new HumanObservationCollector(
                    state.OpenCandidateCount());
                var visited = new HashSet<string>(StringComparer.Ordinal);
                while (!state.IsSolved)
                {
                    if (!ValidateState(state, out var invalidDetail))
                        return Finish(
                            HumanSolveStatus.ContradictionDetected,
                            invalidDetail);
                    var signature = state.Signature();
                    if (!visited.Add(signature))
                        return Finish(
                            HumanSolveStatus.CycleDetected,
                            "The deterministic state repeated.");
                    metrics.VisitedStateCount = visited.Count;
                    observer.RecordVisited(HumanObservationScope.Mainline);
                    if (visited.Count > budget.visitedStateBudget)
                        return Finish(
                            HumanSolveStatus.HumanNodeBudgetExceeded,
                            "Visited-state budget exceeded.");

                    var status = ApplyNextDeterministicRule(
                        state, tier, budget, metrics, trace, out var changed,
                        observer, HumanObservationScope.Mainline, null);
                    if (status != null) return Finish(status.Value, "Deterministic propagation stopped.");
                    if (changed) continue;

                    if (tier >= DifficultyRank.R5)
                    {
                        observer.CaptureFirstStall(
                            CreateFirstStallSnapshot(state));
                        status = TryContradictionElimination(
                            state, tier, budget, metrics, trace, out changed,
                            observer);
                        if (status != null) return Finish(status.Value, "Contradiction search stopped.");
                        if (changed) continue;
                    }
                    observer.CaptureFirstStall(
                        CreateFirstStallSnapshot(state));
                    return Finish(
                        HumanSolveStatus.StalledByAllowedRules,
                        $"No {tier} rule can advance the board.");
                }
                return Finish(HumanSolveStatus.Solved, string.Empty);
            }
            catch (Exception exception)
            {
                return Finish(
                    HumanSolveStatus.InternalError,
                    exception.GetType().Name + ": " + exception.Message);
            }

            HumanSolveResult Finish(HumanSolveStatus status, string detail)
            {
                watch.Stop();
                metrics.ElapsedMilliseconds = watch.ElapsedMilliseconds;
                return new HumanSolveResult(
                    status, trace, tier, metrics, detail, 0f,
                    observer?.Snapshot(trace));
            }
        }

        private static HumanSolveStatus? ApplyNextDeterministicRule(
            SolverState state,
            DifficultyRank tier,
            HumanSolverBudgetProfile budget,
            HumanSolverMetrics metrics,
            List<HumanSolveStep> trace,
            out bool changed,
            HumanObservationCollector observer,
            HumanObservationScope scope,
            HumanObservationCollector.BranchWork branchWork)
        {
            changed = false;
            var eliminationBefore = metrics.CandidateEliminationCount;
            var scanBefore = metrics.UnitScanCount;
            var openCandidatesBefore = state.OpenCandidateCount();
            var candidatesBefore = scope == HumanObservationScope.Mainline
                ? null
                : state.CandidateSnapshot();
            if (!ConsumeDeterministicNode(metrics, budget))
                return HumanSolveStatus.HumanNodeBudgetExceeded;
            observer?.RecordPropagationNode(scope);

            var recordedTrace = trace ?? branchWork?.DeterministicSteps;
            if (TryUnitSingle(
                    state, metrics, recordedTrace, openCandidatesBefore))
            {
                changed = true;
            }
            else if (tier >= DifficultyRank.R2 &&
                (TryRegionLineLock(
                     state, metrics, recordedTrace, openCandidatesBefore) ||
                 TryLineRegionLock(
                     state, metrics, recordedTrace, openCandidatesBefore)))
            {
                changed = true;
            }
            else if (tier >= DifficultyRank.R3 &&
                (TryPairCapacity(state, metrics, recordedTrace,
                     openCandidatesBefore, true) ||
                 TryPairCapacity(state, metrics, recordedTrace,
                     openCandidatesBefore, false)))
            {
                changed = true;
            }
            observer?.RecordUnitScans(
                scope, metrics.UnitScanCount - scanBefore);
            if (changed)
                observer?.RecordRule(
                    scope,
                    metrics.CandidateEliminationCount - eliminationBefore,
                    state.OpenCandidateCount(), branchWork,
                    candidatesBefore == null
                        ? null
                        : state.ChangedUnitKeys(candidatesBefore));
            return null;
        }

        private static HumanSolveStatus? PropagateDeterministic(
            SolverState state,
            HumanSolverBudgetProfile budget,
            HumanSolverMetrics metrics,
            HumanObservationCollector observer,
            HumanObservationScope scope,
            HumanObservationCollector.BranchWork branchWork)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal);
            while (!state.IsSolved)
            {
                if (!ValidateState(state, out _))
                    return HumanSolveStatus.ContradictionDetected;
                if (!visited.Add(state.Signature()))
                    return HumanSolveStatus.CycleDetected;
                metrics.VisitedStateCount++;
                observer?.RecordVisited(scope);
                if (metrics.VisitedStateCount > budget.visitedStateBudget)
                    return HumanSolveStatus.HumanNodeBudgetExceeded;
                var status = ApplyNextDeterministicRule(
                    state, DifficultyRank.R3, budget, metrics,
                    null, out var changed, observer, scope, branchWork);
                if (status != null) return status;
                if (!changed) return HumanSolveStatus.StalledByAllowedRules;
            }
            return HumanSolveStatus.Solved;
        }

        private static HumanSolveStatus? TryContradictionElimination(
            SolverState state,
            DifficultyRank tier,
            HumanSolverBudgetProfile budget,
            HumanSolverMetrics metrics,
            List<HumanSolveStep> trace,
            out bool changed,
            HumanObservationCollector observer)
        {
            changed = false;
            var maxDepth = tier >= DifficultyRank.R5 ? 2 : 1;
            maxDepth = Math.Min(maxDepth, budget.maxAssumptionDepth);
            if (maxDepth <= 0) return null;

            for (var index = 0; index < state.CellCount; index++)
            {
                if (!state.IsOpenCandidate(index)) continue;
                if (++metrics.AssumptionCount > budget.maxAssumptionBranches ||
                    ++metrics.ContradictionBranchCount >
                    budget.contradictionNodeBudget)
                    return HumanSolveStatus.ContradictionBudgetExceeded;
                metrics.MaximumAssumptionDepth =
                    Math.Max(metrics.MaximumAssumptionDepth, 1);

                var outerWork = observer?.BeginAssumption(
                    HumanObservationScope.OuterBranch,
                    state.Position(index), state.OpenCandidateCount(),
                    state.OpenCandidatePositions());

                var branch = state.Clone();
                var outerCandidatesBefore = branch.CandidateSnapshot();
                var outerEliminationsBefore =
                    metrics.CandidateEliminationCount;
                var outerPlaced = branch.TryPlace(index, null, metrics);
                if (outerWork != null)
                {
                    outerWork.Eliminations +=
                        metrics.CandidateEliminationCount -
                        outerEliminationsBefore;
                    foreach (var unit in branch.ChangedUnitKeys(
                                 outerCandidatesBefore))
                        outerWork.AffectedUnits.Add(unit);
                }
                if (!outerPlaced)
                {
                    RecordContradictionElimination(
                        state, index, 1, metrics, trace, observer,
                        outerWork, HumanContradictionKind.ConflictingCellState,
                        "The assumed candidate conflicts with the branch state.",
                        Array.Empty<NestedContradictionEvidence>());
                    changed = true;
                    return null;
                }
                var branchStatus = PropagateDeterministic(
                    branch, budget, metrics, observer,
                    HumanObservationScope.OuterBranch, outerWork);
                var contradicts =
                    branchStatus == HumanSolveStatus.ContradictionDetected;
                var contradictionDepth = 1;
                var contradictionKind = HumanContradictionKind.None;
                var contradictionDetail = string.Empty;
                var nestedEvidence = new List<NestedContradictionEvidence>();
                if (contradicts)
                    ValidateState(
                        branch, out contradictionDetail,
                        out contradictionKind);
                if (!contradicts &&
                    branchStatus == HumanSolveStatus.StalledByAllowedRules &&
                    maxDepth >= 2)
                {
                    var nested = RefuteWithNestedAssumptions(
                        branch, budget, metrics, observer, outerWork);
                    if (nested.status != null) return nested.status;
                    contradicts = nested.contradicts;
                    contradictionKind = nested.kind;
                    contradictionDetail = nested.detail;
                    nestedEvidence = nested.evidence;
                    if (contradicts) contradictionDepth = 2;
                }
                else if (branchStatus.HasValue &&
                         HumanDifficultyEvaluator.IsInfrastructureFailure(
                             branchStatus.Value))
                    return branchStatus.Value;

                if (!contradicts)
                {
                    observer?.RecordRejectedBranch();
                    continue;
                }
                RecordContradictionElimination(
                    state,
                    index,
                    contradictionDepth,
                    metrics,
                    trace,
                    observer,
                    outerWork,
                    contradictionKind,
                    contradictionDetail,
                    nestedEvidence);
                changed = true;
                return null;
            }
            return null;
        }

        private static void RecordContradictionElimination(
            SolverState state,
            int cell,
            int depth,
            HumanSolverMetrics metrics,
            List<HumanSolveStep> trace,
            HumanObservationCollector observer,
            HumanObservationCollector.BranchWork outerWork,
            HumanContradictionKind kind,
            string detail,
            IReadOnlyList<NestedContradictionEvidence> nestedEvidence)
        {
            var openCandidatesBefore = state.OpenCandidateCount();
            var changes = new List<CandidateChange>();
            state.Eliminate(cell, changes, metrics);
            metrics.DeterministicStepCount++;
            trace.Add(CreateStep(
                trace.Count,
                HumanRuleType.BoundedContradiction,
                state,
                cell,
                depth,
                false,
                new[] { state.Position(cell) },
                changes,
                metrics,
                openCandidatesBefore));
            observer?.RecordRule(
                HumanObservationScope.Mainline, changes.Count,
                state.OpenCandidateCount(), null, null);
            observer?.CompleteOuterSuccess(
                outerWork, depth, kind, detail, nestedEvidence);
        }

        // Runs depth-one contradiction eliminations inside the already
        // assumed outer branch. Each B is sequential (never B -> C), so
        // the total nesting remains exactly A -> B.
        private static (bool contradicts, HumanSolveStatus? status,
            HumanContradictionKind kind, string detail,
            List<NestedContradictionEvidence> evidence)
            RefuteWithNestedAssumptions(
                SolverState state,
                HumanSolverBudgetProfile budget,
                HumanSolverMetrics metrics,
                HumanObservationCollector observer,
                HumanObservationCollector.BranchWork outerWork)
        {
            var evidence = new List<NestedContradictionEvidence>();
            while (true)
            {
                if (!ValidateState(state, out var stateDetail,
                        out var stateKind))
                    return (true, null, stateKind, stateDetail, evidence);
                if (state.IsSolved)
                    return (false, null, HumanContradictionKind.None,
                        string.Empty, evidence);

                var baseStatus = PropagateDeterministic(
                    state, budget, metrics, observer,
                    HumanObservationScope.OuterBranch, outerWork);
                if (baseStatus == HumanSolveStatus.ContradictionDetected)
                {
                    ValidateState(state, out stateDetail, out stateKind);
                    return (true, null, stateKind, stateDetail, evidence);
                }
                if (baseStatus == HumanSolveStatus.Solved)
                    return (false, null, HumanContradictionKind.None,
                        string.Empty, evidence);
                if (baseStatus.HasValue &&
                    HumanDifficultyEvaluator.IsInfrastructureFailure(
                        baseStatus.Value))
                    return (false, baseStatus.Value,
                        HumanContradictionKind.None, string.Empty, evidence);

                var eliminated = false;
                for (var candidate = 0;
                     candidate < state.CellCount;
                     candidate++)
                {
                    if (!state.IsOpenCandidate(candidate)) continue;
                    if (++metrics.AssumptionCount >
                            budget.maxAssumptionBranches ||
                        ++metrics.ContradictionBranchCount >
                            budget.contradictionNodeBudget)
                        return (
                            false,
                            HumanSolveStatus
                                .ContradictionBudgetExceeded,
                            HumanContradictionKind.None, string.Empty,
                            evidence);
                    metrics.MaximumAssumptionDepth =
                        Math.Max(metrics.MaximumAssumptionDepth, 2);
                    var nestedWork = observer?.BeginAssumption(
                        HumanObservationScope.NestedBranch,
                        state.Position(candidate), state.OpenCandidateCount(),
                        state.OpenCandidatePositions());
                    var nested = state.Clone();
                    var nestedCandidatesBefore = nested.CandidateSnapshot();
                    var nestedEliminationsBefore =
                        metrics.CandidateEliminationCount;
                    var nestedPlaced = nested.TryPlace(
                        candidate, null, metrics);
                    if (nestedWork != null)
                    {
                        nestedWork.Eliminations +=
                            metrics.CandidateEliminationCount -
                            nestedEliminationsBefore;
                        foreach (var unit in nested.ChangedUnitKeys(
                                     nestedCandidatesBefore))
                            nestedWork.AffectedUnits.Add(unit);
                    }
                    var status = nestedPlaced
                        ? PropagateDeterministic(
                            nested, budget, metrics, observer,
                            HumanObservationScope.NestedBranch, nestedWork)
                        : HumanSolveStatus.ContradictionDetected;
                    if (status == HumanSolveStatus
                            .ContradictionDetected)
                    {
                        ValidateState(
                            nested, out var nestedDetail,
                            out var nestedKind);
                        if (nestedKind == HumanContradictionKind.None)
                        {
                            nestedKind = HumanContradictionKind
                                .ConflictingCellState;
                            nestedDetail =
                                "The nested assumed candidate conflicts with the branch state.";
                        }
                        var nestedProof = observer?.CompleteNestedSuccess(
                            nestedWork, nestedKind);
                        if (nestedProof != null) evidence.Add(nestedProof);
                        state.Eliminate(candidate, null, metrics);
                        if (outerWork != null) outerWork.Eliminations++;
                        eliminated = true;
                        break;
                    }
                    if (status.HasValue &&
                        HumanDifficultyEvaluator
                            .IsInfrastructureFailure(status.Value))
                        return (false, status.Value,
                            HumanContradictionKind.None, string.Empty,
                            evidence);
                    observer?.RecordRejectedBranch();
                }
                if (!eliminated)
                    return (false, null, HumanContradictionKind.None,
                        string.Empty, evidence);
            }
        }

        private static bool TryUnitSingle(
            SolverState state,
            HumanSolverMetrics metrics,
            List<HumanSolveStep> trace,
            int openCandidatesBefore)
        {
            for (var kind = 0; kind < 3; kind++)
            for (var unit = 0; unit < state.Size; unit++)
            {
                metrics.UnitScanCount++;
                if (state.PlacedCount(kind, unit) > 0) continue;
                var cells = state.CandidatesInUnit(kind, unit);
                if (cells.Count != 1) continue;
                var rule = kind == 0
                    ? HumanRuleType.RowSingle
                    : kind == 1
                        ? HumanRuleType.ColumnSingle
                        : HumanRuleType.RegionSingle;
                var changes = new List<CandidateChange>();
                var stepId = trace?.Count ?? -1;
                var parents = state.ProducerStepsInUnit(kind, unit);
                if (!state.TryPlace(cells[0], changes, metrics, stepId))
                    return false;
                metrics.DeterministicStepCount++;
                trace?.Add(CreateStep(
                    trace.Count, rule, state, cells[0], 0, true,
                    new[] { state.Position(cells[0]) }, changes, metrics,
                    openCandidatesBefore, parents, AxisForKind(kind)));
                return true;
            }
            return false;
        }

        private static bool TryRegionLineLock(
            SolverState state,
            HumanSolverMetrics metrics,
            List<HumanSolveStep> trace,
            int openCandidatesBefore)
        {
            for (var region = 0; region < state.Size; region++)
            {
                metrics.UnitScanCount++;
                if (state.RegionPlaced[region] > 0) continue;
                var cells = state.CandidatesInUnit(2, region);
                if (cells.Count < 2) continue;
                var row = cells[0] / state.Size;
                var col = cells[0] % state.Size;
                var sameRow = cells.All(cell => cell / state.Size == row);
                var sameCol = cells.All(cell => cell % state.Size == col);
                var changes = new List<CandidateChange>();
                var stepId = trace?.Count ?? -1;
                var parents = state.ProducerStepsInUnit(2, region);
                if (sameRow)
                    foreach (var cell in state.CandidatesInUnit(0, row))
                        if (state.Regions[cell] != region)
                            state.Eliminate(cell, changes, metrics, stepId);
                if (sameCol)
                    foreach (var cell in state.CandidatesInUnit(1, col))
                        if (state.Regions[cell] != region)
                            state.Eliminate(cell, changes, metrics, stepId);
                if (changes.Count == 0) continue;
                metrics.DeterministicStepCount++;
                trace?.Add(CreateStep(
                    trace.Count, HumanRuleType.RegionLineLock,
                    state, cells[0], 0, false,
                    cells.Select(state.Position).ToArray(), changes, metrics,
                    openCandidatesBefore, parents,
                    sameRow && sameCol ? ReasoningAxis.Mixed :
                    sameRow ? ReasoningAxis.Row : ReasoningAxis.Column));
                return true;
            }
            return false;
        }

        private static bool TryLineRegionLock(
            SolverState state,
            HumanSolverMetrics metrics,
            List<HumanSolveStep> trace,
            int openCandidatesBefore)
        {
            for (var kind = 0; kind < 2; kind++)
            for (var unit = 0; unit < state.Size; unit++)
            {
                metrics.UnitScanCount++;
                if (state.PlacedCount(kind, unit) > 0) continue;
                var cells = state.CandidatesInUnit(kind, unit);
                if (cells.Count < 2) continue;
                var region = state.Regions[cells[0]];
                if (cells.Any(cell => state.Regions[cell] != region))
                    continue;
                var changes = new List<CandidateChange>();
                var stepId = trace?.Count ?? -1;
                var parents = state.ProducerStepsInUnit(kind, unit);
                foreach (var cell in state.CandidatesInUnit(2, region))
                {
                    var outside = kind == 0
                        ? cell / state.Size != unit
                        : cell % state.Size != unit;
                    if (outside)
                        state.Eliminate(cell, changes, metrics, stepId);
                }
                if (changes.Count == 0) continue;
                metrics.DeterministicStepCount++;
                trace?.Add(CreateStep(
                    trace.Count, HumanRuleType.LineRegionLock,
                    state, cells[0], 0, false,
                    cells.Select(state.Position).ToArray(), changes, metrics,
                    openCandidatesBefore, parents, AxisForKind(kind)));
                return true;
            }
            return false;
        }

        // Hall subset of size two. Two source units restricted to two target
        // units reserve that capacity, so other source units cannot use it.
        private static bool TryPairCapacity(
            SolverState state,
            HumanSolverMetrics metrics,
            List<HumanSolveStep> trace,
            int openCandidatesBefore,
            bool multiUnit)
        {
            var mappings = multiUnit ? new[]
            {
                (source: 2, target: 0), // regions -> rows
                (source: 2, target: 1), // regions -> columns
                (source: 0, target: 2), // rows -> regions
                (source: 1, target: 2)  // columns -> regions
            } : new[]
            {
                (source: 0, target: 1), // rows -> columns
                (source: 1, target: 0)  // columns -> rows
            };
            foreach (var mapping in mappings)
            for (var first = 0; first < state.Size; first++)
            for (var second = first + 1; second < state.Size; second++)
            {
                metrics.UnitScanCount++;
                if (state.PlacedCount(mapping.source, first) > 0 ||
                    state.PlacedCount(mapping.source, second) > 0)
                    continue;
                var sourceCells = state.CandidatesInUnit(
                    mapping.source, first);
                sourceCells.AddRange(state.CandidatesInUnit(
                    mapping.source, second));
                var targets = sourceCells
                    .Select(cell => state.UnitOfCell(mapping.target, cell))
                    .Distinct()
                    .OrderBy(value => value)
                    .ToArray();
                if (targets.Length != 2) continue;

                var changes = new List<CandidateChange>();
                var stepId = trace?.Count ?? -1;
                var parents = state.ProducerStepsInUnits(
                    mapping.source, first, second);
                foreach (var target in targets)
                foreach (var cell in state.CandidatesInUnit(
                             mapping.target, target))
                {
                    var sourceUnit = state.UnitOfCell(
                        mapping.source, cell);
                    if (sourceUnit != first && sourceUnit != second)
                        state.Eliminate(cell, changes, metrics, stepId);
                }
                if (changes.Count == 0) continue;
                metrics.DeterministicStepCount++;
                trace?.Add(CreateStep(
                    trace.Count,
                    multiUnit ? HumanRuleType.MultiUnitCapacity :
                        HumanRuleType.UnitSubsetLock,
                    state,
                    sourceCells[0],
                    0,
                    false,
                    sourceCells.Distinct()
                        .OrderBy(cell => cell)
                        .Select(state.Position)
                        .ToArray(),
                    changes,
                    metrics,
                    openCandidatesBefore,
                    parents,
                    mapping.target == 2
                        ? AxisForKind(mapping.source)
                        : AxisForKind(mapping.target)));
                return true;
            }
            return false;
        }

        private static HumanSolveStep CreateStep(
            int index,
            HumanRuleType rule,
            SolverState state,
            int target,
            int depth,
            bool placement,
            IReadOnlyList<CellPosition> sources,
            IReadOnlyList<CandidateChange> changes,
            HumanSolverMetrics metrics,
            int openCandidatesBefore = -1,
            IReadOnlyList<int> parentStepIds = null,
            ReasoningAxis axis = ReasoningAxis.Direct)
        {
            var parentDepth = parentStepIds == null || traceDepths == null
                ? 0
                : parentStepIds.Where(traceDepths.ContainsKey)
                    .Select(value => traceDepths[value]).DefaultIfEmpty(0).Max();
            var step = new HumanSolveStep(
                index,
                rule,
                HumanSolveStep.TierForRule(rule, depth),
                state.Position(target),
                state.Regions[target],
                depth,
                placement,
                sources,
                changes?.Select(change => change.Cell).ToArray(),
                changes,
                $"human.{rule}",
                metrics,
                openCandidatesBefore,
                state.OpenCandidateCount(),
                parentStepIds,
                CreatedConstraints(state, changes),
                axis,
                parentDepth + 1);
            traceDepths[index] = step.LogicalDependencyDepth;
            return step;
        }

        [ThreadStatic] private static Dictionary<int, int> traceDepths;

        private static ReasoningAxis AxisForKind(int kind) => kind == 0
            ? ReasoningAxis.Row
            : kind == 1 ? ReasoningAxis.Column : ReasoningAxis.Region;

        private static IReadOnlyList<string> CreatedConstraints(
            SolverState state,
            IReadOnlyList<CandidateChange> changes)
        {
            if (changes == null || changes.Count == 0)
                return Array.Empty<string>();
            var values = new HashSet<string>(StringComparer.Ordinal);
            foreach (var change in changes)
            {
                values.Add($"Row:{change.Cell.Row}");
                values.Add($"Column:{change.Cell.Col}");
                var cell = change.Cell.Row * state.Size + change.Cell.Col;
                values.Add($"Region:{state.Regions[cell]}");
            }
            return values.OrderBy(value => value, StringComparer.Ordinal)
                .ToArray();
        }

        private static bool ConsumeDeterministicNode(
            HumanSolverMetrics metrics,
            HumanSolverBudgetProfile budget)
        {
            metrics.PropagationNodeCount++;
            return metrics.PropagationNodeCount <=
                   budget.deterministicNodeBudget;
        }

        private static bool ValidateState(
            SolverState state,
            out string detail) =>
            ValidateState(state, out detail, out _);

        private static bool ValidateState(
            SolverState state,
            out string detail,
            out HumanContradictionKind kind)
        {
            for (var i = 0; i < state.Size; i++)
            {
                if (state.RowPlaced[i] > 1 ||
                    state.ColumnPlaced[i] > 1 ||
                    state.RegionPlaced[i] > 1)
                {
                    detail = "A unit contains more than one cat.";
                    kind = HumanContradictionKind.UnitCapacityExceeded;
                    return false;
                }
                if (state.RowPlaced[i] == 0 &&
                    state.CandidatesInUnit(0, i).Count == 0)
                {
                    detail = $"Row {i} has no candidate.";
                    kind = HumanContradictionKind.RowWithoutCandidate;
                    return false;
                }
                if (state.ColumnPlaced[i] == 0 &&
                    state.CandidatesInUnit(1, i).Count == 0)
                {
                    detail = $"Column {i} has no candidate.";
                    kind = HumanContradictionKind.ColumnWithoutCandidate;
                    return false;
                }
                if (state.RegionPlaced[i] == 0 &&
                    state.CandidatesInUnit(2, i).Count == 0)
                {
                    detail = $"Region {i} has no candidate.";
                    kind = HumanContradictionKind.RegionWithoutCandidate;
                    return false;
                }
            }
            for (var a = 0; a < state.CellCount; a++)
            {
                if (!state.Cats[a]) continue;
                var ar = a / state.Size;
                var ac = a % state.Size;
                for (var b = a + 1; b < state.CellCount; b++)
                {
                    if (!state.Cats[b]) continue;
                    if (Math.Abs(ar - b / state.Size) <= 1 &&
                        Math.Abs(ac - b % state.Size) <= 1)
                    {
                        detail = "Two cats touch.";
                        kind = HumanContradictionKind.AdjacentCats;
                        return false;
                    }
                }
            }
            detail = string.Empty;
            kind = HumanContradictionKind.None;
            return true;
        }

        private static FirstStallSnapshot CreateFirstStallSnapshot(
            SolverState state)
        {
            var unresolvedRows = 0;
            var unresolvedColumns = 0;
            var unresolvedRegions = 0;
            var two = 0;
            var threeOrMore = 0;
            for (var kind = 0; kind < 3; kind++)
            for (var unit = 0; unit < state.Size; unit++)
            {
                if (state.PlacedCount(kind, unit) > 0) continue;
                if (kind == 0) unresolvedRows++;
                else if (kind == 1) unresolvedColumns++;
                else unresolvedRegions++;
                var count = state.CandidatesInUnit(kind, unit)
                    .Count(state.IsOpenCandidate);
                if (count == 2) two++;
                else if (count >= 3) threeOrMore++;
            }
            var open = state.OpenCandidateCount();
            return new FirstStallSnapshot(
                open, open, unresolvedRows, unresolvedColumns,
                unresolvedRegions, two, threeOrMore,
                state.OpenCandidatePositions(),
                BuildGroups(0), BuildGroups(1), BuildGroups(2));

            IReadOnlyList<UnitCandidateGroup> BuildGroups(int kind)
            {
                var groups = new List<UnitCandidateGroup>();
                for (var unit = 0; unit < state.Size; unit++)
                {
                    if (state.PlacedCount(kind, unit) > 0) continue;
                    var candidates = state.CandidatesInUnit(kind, unit)
                        .Where(state.IsOpenCandidate)
                        .OrderBy(cell => cell)
                        .Select(state.Position)
                        .ToArray();
                    groups.Add(new UnitCandidateGroup(unit, candidates));
                }
                return groups;
            }
        }

        private sealed class SolverState
        {
            public int Size { get; private set; }
            public int CellCount => Size * Size;
            public int[] Regions { get; private set; }
            public bool[] Candidates { get; private set; }
            public int[] CandidateProducerStepIds { get; private set; }
            public bool[] Cats { get; private set; }
            public int[] RowPlaced { get; private set; }
            public int[] ColumnPlaced { get; private set; }
            public int[] RegionPlaced { get; private set; }
            public bool IsSolved => RowPlaced.Sum() == Size;

            public static SolverState Create(
                int size,
                IReadOnlyList<int> source)
            {
                if (size <= 0 || source == null ||
                    source.Count != size * size)
                    return null;
                var ids = new List<int>();
                var regions = new int[source.Count];
                for (var i = 0; i < source.Count; i++)
                {
                    if (source[i] < 0) return null;
                    var normalized = ids.IndexOf(source[i]);
                    if (normalized < 0)
                    {
                        ids.Add(source[i]);
                        normalized = ids.Count - 1;
                    }
                    regions[i] = normalized;
                }
                if (ids.Count != size) return null;
                return new SolverState
                {
                    Size = size,
                    Regions = regions,
                    Candidates = Enumerable.Repeat(
                        true, size * size).ToArray(),
                    CandidateProducerStepIds = Enumerable.Repeat(
                        -1, size * size).ToArray(),
                    Cats = new bool[size * size],
                    RowPlaced = new int[size],
                    ColumnPlaced = new int[size],
                    RegionPlaced = new int[size]
                };
            }

            public SolverState Clone() => new()
            {
                Size = Size,
                Regions = (int[])Regions.Clone(),
                Candidates = (bool[])Candidates.Clone(),
                CandidateProducerStepIds =
                    (int[])CandidateProducerStepIds.Clone(),
                Cats = (bool[])Cats.Clone(),
                RowPlaced = (int[])RowPlaced.Clone(),
                ColumnPlaced = (int[])ColumnPlaced.Clone(),
                RegionPlaced = (int[])RegionPlaced.Clone()
            };

            public int PlacedCount(int kind, int unit) =>
                kind == 0 ? RowPlaced[unit] :
                kind == 1 ? ColumnPlaced[unit] :
                RegionPlaced[unit];

            public int UnitOfCell(int kind, int cell) =>
                kind == 0 ? cell / Size :
                kind == 1 ? cell % Size :
                Regions[cell];

            public List<int> CandidatesInUnit(int kind, int unit)
            {
                var result = new List<int>();
                for (var cell = 0; cell < CellCount; cell++)
                    if (Candidates[cell] &&
                        UnitOfCell(kind, cell) == unit)
                        result.Add(cell);
                return result;
            }

            public bool IsOpenCandidate(int cell) =>
                Candidates[cell] &&
                !Cats[cell] &&
                RowPlaced[cell / Size] == 0 &&
                ColumnPlaced[cell % Size] == 0 &&
                RegionPlaced[Regions[cell]] == 0;

            public int OpenCandidateCount()
            {
                var count = 0;
                for (var cell = 0; cell < CellCount; cell++)
                    if (IsOpenCandidate(cell)) count++;
                return count;
            }

            public IReadOnlyList<CellPosition> OpenCandidatePositions()
            {
                var result = new List<CellPosition>();
                for (var cell = 0; cell < CellCount; cell++)
                    if (IsOpenCandidate(cell)) result.Add(Position(cell));
                return result;
            }

            public bool[] CandidateSnapshot() =>
                (bool[])Candidates.Clone();

            public IReadOnlyList<int> ChangedUnitKeys(bool[] before)
            {
                var units = new HashSet<int>();
                if (before == null || before.Length != Candidates.Length)
                    return Array.Empty<int>();
                for (var cell = 0; cell < CellCount; cell++)
                {
                    if (before[cell] == Candidates[cell]) continue;
                    units.Add(cell / Size);
                    units.Add(Size + cell % Size);
                    units.Add(Size * 2 + Regions[cell]);
                }
                return units.OrderBy(value => value).ToArray();
            }

            public IReadOnlyList<int> ProducerStepsInUnit(int kind, int unit) =>
                Enumerable.Range(0, CellCount)
                    .Where(cell => UnitOfCell(kind, cell) == unit &&
                                   CandidateProducerStepIds[cell] >= 0)
                    .Select(cell => CandidateProducerStepIds[cell])
                    .Distinct().OrderBy(value => value).ToArray();

            public IReadOnlyList<int> ProducerStepsInUnits(
                int kind, int first, int second) =>
                ProducerStepsInUnit(kind, first)
                    .Concat(ProducerStepsInUnit(kind, second))
                    .Distinct().OrderBy(value => value).ToArray();

            public List<int> FirstUnresolvedRowCandidates()
            {
                var best = new List<int>();
                for (var row = 0; row < Size; row++)
                {
                    if (RowPlaced[row] > 0) continue;
                    var current = CandidatesInUnit(0, row)
                        .Where(IsOpenCandidate).ToList();
                    if (current.Count > 1 &&
                        (best.Count == 0 || current.Count < best.Count))
                        best = current;
                }
                return best;
            }

            public bool TryPlace(
                int cell,
                List<CandidateChange> changes,
                HumanSolverMetrics metrics,
                int producerStepId = -1)
            {
                if (!IsOpenCandidate(cell)) return false;
                var row = cell / Size;
                var col = cell % Size;
                var region = Regions[cell];
                for (var other = 0; other < CellCount; other++)
                {
                    if (!Cats[other]) continue;
                    if (Math.Abs(row - other / Size) <= 1 &&
                        Math.Abs(col - other % Size) <= 1)
                        return false;
                }
                Cats[cell] = true;
                RowPlaced[row]++;
                ColumnPlaced[col]++;
                RegionPlaced[region]++;
                for (var other = 0; other < CellCount; other++)
                {
                    if (other == cell || !Candidates[other]) continue;
                    var otherRow = other / Size;
                    var otherCol = other % Size;
                    if (otherRow == row ||
                        otherCol == col ||
                        Regions[other] == region ||
                        Math.Abs(otherRow - row) <= 1 &&
                        Math.Abs(otherCol - col) <= 1)
                        Eliminate(other, changes, metrics, producerStepId);
                }
                return true;
            }

            public void Eliminate(
                int cell,
                List<CandidateChange> changes,
                HumanSolverMetrics metrics,
                int producerStepId = -1)
            {
                if (!Candidates[cell] || Cats[cell]) return;
                Candidates[cell] = false;
                CandidateProducerStepIds[cell] = producerStepId;
                metrics.CandidateEliminationCount++;
                changes?.Add(new CandidateChange(
                    Position(cell), false));
            }

            public CellPosition Position(int cell) =>
                new(cell / Size, cell % Size);

            public string Signature()
            {
                var chars = new char[CellCount];
                for (var i = 0; i < CellCount; i++)
                    chars[i] = Cats[i] ? 'C' :
                        Candidates[i] ? '1' : '0';
                return new string(chars);
            }
        }
    }
}
