using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum HumanObservationScope
    {
        Mainline,
        OuterBranch,
        NestedBranch
    }

    public enum HardestRequiredTechnique
    {
        None,
        BasicSingle,
        LineRegionLock,
        GroupCapacity,
        AssumptionDepth1,
        AssumptionDepth2,
        ChainedConstraintReasoning
    }

    public enum ContradictionOutcome
    {
        CandidateRefuted
    }

    public enum HumanContradictionKind
    {
        None,
        RowWithoutCandidate,
        ColumnWithoutCandidate,
        RegionWithoutCandidate,
        UnitCapacityExceeded,
        AdjacentCats,
        ConflictingCellState,
        InvariantViolation
    }

    public sealed class UnitCandidateGroup
    {
        public int UnitIndex { get; }
        public IReadOnlyList<CellPosition> Candidates { get; }

        public UnitCandidateGroup(
            int unitIndex,
            IReadOnlyList<CellPosition> candidates)
        {
            UnitIndex = unitIndex;
            Candidates = (candidates ?? Array.Empty<CellPosition>())
                .OrderBy(cell => cell.Row)
                .ThenBy(cell => cell.Col)
                .ToArray();
        }
    }

    public sealed class FirstStallSnapshot
    {
        public int OpenCandidateCount { get; }
        public int OpenCellCount { get; }
        public int UnresolvedRowCount { get; }
        public int UnresolvedColumnCount { get; }
        public int UnresolvedRegionCount { get; }
        public int UnitsWithTwoCandidates { get; }
        public int UnitsWithThreeOrMoreCandidates { get; }
        public IReadOnlyList<CellPosition> OpenCandidates { get; }
        public IReadOnlyList<UnitCandidateGroup> UnresolvedRows { get; }
        public IReadOnlyList<UnitCandidateGroup> UnresolvedColumns { get; }
        public IReadOnlyList<UnitCandidateGroup> UnresolvedRegions { get; }

        public FirstStallSnapshot(
            int openCandidates,
            int openCells,
            int unresolvedRows,
            int unresolvedColumns,
            int unresolvedRegions,
            int unitsWithTwoCandidates,
            int unitsWithThreeOrMoreCandidates,
            IReadOnlyList<CellPosition> openCandidateCells = null,
            IReadOnlyList<UnitCandidateGroup> unresolvedRowCandidates = null,
            IReadOnlyList<UnitCandidateGroup> unresolvedColumnCandidates = null,
            IReadOnlyList<UnitCandidateGroup> unresolvedRegionCandidates = null)
        {
            OpenCandidateCount = openCandidates;
            OpenCellCount = openCells;
            UnresolvedRowCount = unresolvedRows;
            UnresolvedColumnCount = unresolvedColumns;
            UnresolvedRegionCount = unresolvedRegions;
            UnitsWithTwoCandidates = unitsWithTwoCandidates;
            UnitsWithThreeOrMoreCandidates = unitsWithThreeOrMoreCandidates;
            OpenCandidates = (openCandidateCells ??
                              Array.Empty<CellPosition>())
                .OrderBy(cell => cell.Row)
                .ThenBy(cell => cell.Col)
                .ToArray();
            UnresolvedRows = SortGroups(unresolvedRowCandidates);
            UnresolvedColumns = SortGroups(unresolvedColumnCandidates);
            UnresolvedRegions = SortGroups(unresolvedRegionCandidates);
        }

        private static IReadOnlyList<UnitCandidateGroup> SortGroups(
            IReadOnlyList<UnitCandidateGroup> groups) =>
            (groups ?? Array.Empty<UnitCandidateGroup>())
            .OrderBy(group => group.UnitIndex)
            .ToArray();
    }

    public sealed class NestedContradictionEvidence
    {
        public CellPosition AssumedCell { get; }
        public HumanContradictionKind Kind { get; }
        public int DeterministicRuleApplications { get; }
        public int CandidateEliminations { get; }
        public int AffectedUnitCount { get; }
        public int CandidatesAtBranchStart { get; }

        public NestedContradictionEvidence(
            CellPosition assumedCell,
            HumanContradictionKind kind,
            int deterministicRuleApplications,
            int candidateEliminations,
            int affectedUnitCount,
            int candidatesAtBranchStart)
        {
            AssumedCell = assumedCell;
            Kind = kind;
            DeterministicRuleApplications = deterministicRuleApplications;
            CandidateEliminations = candidateEliminations;
            AffectedUnitCount = affectedUnitCount;
            CandidatesAtBranchStart = candidatesAtBranchStart;
        }
    }

    public sealed class ContradictionEvidence
    {
        public CellPosition AssumedCell { get; }
        public int AssumptionDepth { get; }
        public ContradictionOutcome Outcome { get; }
        public HumanContradictionKind Kind { get; }
        public string Detail { get; }
        public int DirectDeterministicRuleApplications { get; }
        public int DirectCandidateEliminations { get; }
        public int AffectedUnitCount { get; }
        public int CandidatesAtBranchStart { get; }
        public IReadOnlyList<NestedContradictionEvidence> NestedEvidence { get; }
        public int NestedProofLength { get; }
        public int TotalProofLength { get; }
        public IReadOnlyList<CellPosition> BranchStartCandidates { get; }
        public IReadOnlyList<HumanSolveStep> DeterministicSteps { get; }
        public IReadOnlyList<CellPosition> AffectedCells { get; }

        public ContradictionEvidence(
            CellPosition assumedCell,
            int assumptionDepth,
            HumanContradictionKind kind,
            string detail,
            int directSteps,
            int directEliminations,
            int affectedUnits,
            int candidatesAtBranchStart,
            IReadOnlyList<NestedContradictionEvidence> nestedEvidence,
            IReadOnlyList<CellPosition> branchStartCandidates = null,
            IReadOnlyList<HumanSolveStep> deterministicSteps = null,
            IReadOnlyList<CellPosition> affectedCells = null)
        {
            AssumedCell = assumedCell;
            AssumptionDepth = assumptionDepth;
            Outcome = ContradictionOutcome.CandidateRefuted;
            Kind = kind;
            Detail = detail ?? string.Empty;
            DirectDeterministicRuleApplications = directSteps;
            DirectCandidateEliminations = directEliminations;
            AffectedUnitCount = affectedUnits;
            CandidatesAtBranchStart = candidatesAtBranchStart;
            NestedEvidence = (nestedEvidence ?? Array.Empty<NestedContradictionEvidence>()).ToArray();
            NestedProofLength = NestedEvidence.Sum(value => value.DeterministicRuleApplications);
            TotalProofLength = DirectDeterministicRuleApplications + NestedProofLength;
            BranchStartCandidates = SortCells(branchStartCandidates);
            DeterministicSteps = (deterministicSteps ??
                                  Array.Empty<HumanSolveStep>()).ToArray();
            AffectedCells = SortCells(affectedCells);
        }

        private static IReadOnlyList<CellPosition> SortCells(
            IReadOnlyList<CellPosition> cells) =>
            (cells ?? Array.Empty<CellPosition>())
            .GroupBy(cell => (cell.Row, cell.Col))
            .Select(group => group.First())
            .OrderBy(cell => cell.Row)
            .ThenBy(cell => cell.Col)
            .ToArray();
    }

    public sealed class PlayerSolveMetrics
    {
        public int MainlineStepCount { get; }
        public int MainlineCandidateEliminationCount { get; }
        public int MainlineVisitedStateCount { get; }
        public int SuccessfulMainlineAssumptionCount { get; }
        public int SuccessfulContradictionCount { get; }
        public int SupportingNestedAssumptionCount { get; }
        public int MaximumSuccessfulAssumptionDepth { get; }
        public int ContradictionProofLengthTotal { get; }
        public int ContradictionProofLengthMaximum { get; }
        public long AmbiguityAreaRaw { get; }
        public int InitialCandidateCount { get; }
        public int AmbiguityStepDenominator { get; }
        public FirstStallSnapshot FirstStall { get; }

        public PlayerSolveMetrics(
            int steps, int eliminations, int visited,
            int successfulAssumptions, int successfulContradictions,
            int nestedAssumptions, int maximumDepth,
            int proofTotal, int proofMaximum, long ambiguityArea,
            int initialCandidates, int ambiguitySteps,
            FirstStallSnapshot firstStall)
        {
            MainlineStepCount = steps;
            MainlineCandidateEliminationCount = eliminations;
            MainlineVisitedStateCount = visited;
            SuccessfulMainlineAssumptionCount = successfulAssumptions;
            SuccessfulContradictionCount = successfulContradictions;
            SupportingNestedAssumptionCount = nestedAssumptions;
            MaximumSuccessfulAssumptionDepth = maximumDepth;
            ContradictionProofLengthTotal = proofTotal;
            ContradictionProofLengthMaximum = proofMaximum;
            AmbiguityAreaRaw = ambiguityArea;
            InitialCandidateCount = initialCandidates;
            AmbiguityStepDenominator = ambiguitySteps;
            FirstStall = firstStall;
        }
    }

    public sealed class SolverSearchMetrics
    {
        public int AttemptedAssumptionCount { get; }
        public int ExploredBranchCount { get; }
        public int RejectedNonUsefulBranchCount { get; }
        public int MainlineVisitedStateCount { get; }
        public int BranchVisitedStateCount { get; }
        public int MainlineUnitScanCount { get; }
        public int BranchUnitScanCount { get; }
        public int MainlinePropagationNodeCount { get; }
        public int BranchPropagationNodeCount { get; }

        public SolverSearchMetrics(
            int attempted, int explored, int rejected,
            int mainVisited, int branchVisited,
            int mainScans, int branchScans,
            int mainNodes, int branchNodes)
        {
            AttemptedAssumptionCount = attempted;
            ExploredBranchCount = explored;
            RejectedNonUsefulBranchCount = rejected;
            MainlineVisitedStateCount = mainVisited;
            BranchVisitedStateCount = branchVisited;
            MainlineUnitScanCount = mainScans;
            BranchUnitScanCount = branchScans;
            MainlinePropagationNodeCount = mainNodes;
            BranchPropagationNodeCount = branchNodes;
        }
    }

    public sealed class HumanDifficultyComplexity
    {
        public const int CurrentMetricsSchemaVersion = 1;
        public int MetricsSchemaVersion => CurrentMetricsSchemaVersion;
        public int MainlineStepsRaw { get; }
        public int MainlineEliminationsRaw { get; }
        public int SuccessfulAssumptionsRaw { get; }
        public int SuccessfulContradictionsRaw { get; }
        public int MaximumAssumptionDepthRaw { get; }
        public int ContradictionProofLengthRaw { get; }
        public long AmbiguityAreaRaw { get; }
        public int InitialCandidateDenominator { get; }
        public int MainlineStepDenominator { get; }
        public bool FirstStallSupported { get; }
        public bool ContradictionEvidenceSupported => true;
        public bool DependencyChainSupported => true;

        public HumanDifficultyComplexity(PlayerSolveMetrics metrics)
        {
            metrics ??= new PlayerSolveMetrics(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, null);
            MainlineStepsRaw = metrics.MainlineStepCount;
            MainlineEliminationsRaw = metrics.MainlineCandidateEliminationCount;
            SuccessfulAssumptionsRaw = metrics.SuccessfulMainlineAssumptionCount;
            SuccessfulContradictionsRaw = metrics.SuccessfulContradictionCount;
            MaximumAssumptionDepthRaw = metrics.MaximumSuccessfulAssumptionDepth;
            ContradictionProofLengthRaw = metrics.ContradictionProofLengthTotal;
            AmbiguityAreaRaw = metrics.AmbiguityAreaRaw;
            InitialCandidateDenominator = metrics.InitialCandidateCount;
            MainlineStepDenominator = metrics.AmbiguityStepDenominator;
            FirstStallSupported = metrics.FirstStall != null;
        }
    }

    public sealed class HumanSolverObservability
    {
        public PlayerSolveMetrics PlayerMetrics { get; }
        public SolverSearchMetrics SearchMetrics { get; }
        public FirstStallSnapshot FirstStall => PlayerMetrics.FirstStall;
        public IReadOnlyList<ContradictionEvidence> Contradictions { get; }
        public HumanDifficultyComplexity Complexity { get; }
        public HardestRequiredTechnique HardestTechnique { get; }

        public HumanSolverObservability(
            PlayerSolveMetrics player,
            SolverSearchMetrics search,
            IReadOnlyList<ContradictionEvidence> contradictions,
            HardestRequiredTechnique hardest)
        {
            PlayerMetrics = player;
            SearchMetrics = search;
            Contradictions = (contradictions ?? Array.Empty<ContradictionEvidence>()).ToArray();
            Complexity = new HumanDifficultyComplexity(player);
            HardestTechnique = hardest;
        }
    }

    internal sealed class HumanObservationCollector
    {
        internal sealed class BranchWork
        {
            public HumanObservationScope Scope { get; }
            public CellPosition AssumedCell { get; }
            public int CandidatesAtStart { get; }
            public int Steps { get; set; }
            public int Eliminations { get; set; }
            public HashSet<int> AffectedUnits { get; } = new();
            public IReadOnlyList<CellPosition> BranchStartCandidates { get; }
            public List<HumanSolveStep> DeterministicSteps { get; } = new();

            public BranchWork(
                HumanObservationScope scope,
                CellPosition assumedCell,
                int candidatesAtStart,
                IReadOnlyList<CellPosition> branchStartCandidates)
            {
                Scope = scope;
                AssumedCell = assumedCell;
                CandidatesAtStart = candidatesAtStart;
                BranchStartCandidates = (branchStartCandidates ??
                    Array.Empty<CellPosition>()).ToArray();
            }
        }

        private int mainSteps;
        private int mainEliminations;
        private int mainVisited;
        private int attemptedAssumptions;
        private int exploredBranches;
        private int rejectedBranches;
        private int branchVisited;
        private int mainScans;
        private int branchScans;
        private int mainNodes;
        private int branchNodes;
        private int successfulAssumptions;
        private int successfulContradictions;
        private int nestedSuccessful;
        private int maximumSuccessfulDepth;
        private long ambiguityArea;
        private int ambiguitySteps;
        private readonly int initialCandidates;
        private FirstStallSnapshot firstStall;
        private readonly List<ContradictionEvidence> evidence = new();

        public HumanObservationCollector(int initialCandidates) =>
            this.initialCandidates = initialCandidates;

        public BranchWork BeginAssumption(
            HumanObservationScope scope,
            CellPosition cell,
            int candidatesAtStart,
            IReadOnlyList<CellPosition> branchStartCandidates)
        {
            attemptedAssumptions++;
            exploredBranches++;
            return new BranchWork(
                scope, cell, candidatesAtStart, branchStartCandidates);
        }

        public void RecordRule(
            HumanObservationScope scope,
            int eliminationCount,
            int remainingCandidates,
            BranchWork branch,
            IReadOnlyList<int> affectedUnits)
        {
            if (scope == HumanObservationScope.Mainline)
            {
                mainSteps++;
                mainEliminations += eliminationCount;
                ambiguityArea += remainingCandidates;
                ambiguitySteps++;
                return;
            }
            if (branch == null) return;
            branch.Steps++;
            branch.Eliminations += eliminationCount;
            if (affectedUnits == null) return;
            foreach (var unit in affectedUnits) branch.AffectedUnits.Add(unit);
        }

        public void RecordVisited(HumanObservationScope scope)
        {
            if (scope == HumanObservationScope.Mainline) mainVisited++;
            else branchVisited++;
        }

        public void RecordUnitScans(HumanObservationScope scope, int count)
        {
            if (count <= 0) return;
            if (scope == HumanObservationScope.Mainline) mainScans += count;
            else branchScans += count;
        }

        public void RecordPropagationNode(HumanObservationScope scope)
        {
            if (scope == HumanObservationScope.Mainline) mainNodes++;
            else branchNodes++;
        }

        public void RecordRejectedBranch() => rejectedBranches++;

        public void CaptureFirstStall(FirstStallSnapshot snapshot)
        {
            if (firstStall == null) firstStall = snapshot;
        }

        public NestedContradictionEvidence CompleteNestedSuccess(
            BranchWork branch,
            HumanContradictionKind kind)
        {
            nestedSuccessful++;
            return new NestedContradictionEvidence(
                branch.AssumedCell, kind, branch.Steps,
                branch.Eliminations, branch.AffectedUnits.Count,
                branch.CandidatesAtStart);
        }

        public void CompleteOuterSuccess(
            BranchWork branch,
            int depth,
            HumanContradictionKind kind,
            string detail,
            IReadOnlyList<NestedContradictionEvidence> nested)
        {
            successfulAssumptions++;
            successfulContradictions++;
            maximumSuccessfulDepth = Math.Max(maximumSuccessfulDepth, depth);
            evidence.Add(new ContradictionEvidence(
                branch.AssumedCell, depth, kind, detail,
                branch.Steps, branch.Eliminations,
                branch.AffectedUnits.Count, branch.CandidatesAtStart,
                nested,
                branch.BranchStartCandidates,
                branch.DeterministicSteps,
                branch.DeterministicSteps
                    .SelectMany(step => step.AffectedCells)
                    .ToArray()));
        }

        public HumanSolverObservability Snapshot(
            IReadOnlyList<HumanSolveStep> trace)
        {
            var proofTotal = evidence.Sum(item => item.TotalProofLength);
            var proofMax = evidence.Count == 0 ? 0 : evidence.Max(item => item.TotalProofLength);
            var player = new PlayerSolveMetrics(
                mainSteps, mainEliminations, mainVisited,
                successfulAssumptions, successfulContradictions,
                nestedSuccessful, maximumSuccessfulDepth,
                proofTotal, proofMax, ambiguityArea,
                initialCandidates, ambiguitySteps, firstStall);
            var search = new SolverSearchMetrics(
                attemptedAssumptions, exploredBranches, rejectedBranches,
                mainVisited, branchVisited, mainScans, branchScans,
                mainNodes, branchNodes);
            return new HumanSolverObservability(
                player, search, evidence, ResolveHardest(trace, evidence));
        }

        private static HardestRequiredTechnique ResolveHardest(
            IReadOnlyList<HumanSolveStep> trace,
            IReadOnlyList<ContradictionEvidence> contradictions)
        {
            if (contradictions.Any(value => value.AssumptionDepth >= 2))
                return HardestRequiredTechnique.AssumptionDepth2;
            if (contradictions.Count > 0)
                return HardestRequiredTechnique.AssumptionDepth1;
            if (ReasoningDependencyAnalyzer.Analyze(trace).Qualifies(
                    HumanDifficultyEvaluationProfile.R4Thresholds))
                return HardestRequiredTechnique
                    .ChainedConstraintReasoning;
            if (trace.Any(step => step.Rule == HumanRuleType.UnitSubsetLock ||
                                  step.Rule == HumanRuleType.MultiUnitCapacity))
                return HardestRequiredTechnique.GroupCapacity;
            if (trace.Any(step => step.Rule == HumanRuleType.RegionLineLock ||
                                  step.Rule == HumanRuleType.LineRegionLock))
                return HardestRequiredTechnique.LineRegionLock;
            return trace.Count > 0
                ? HardestRequiredTechnique.BasicSingle
                : HardestRequiredTechnique.None;
        }
    }
}
