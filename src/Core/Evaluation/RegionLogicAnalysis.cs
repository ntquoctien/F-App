using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Meowdoku.Generation
{
    public enum LogicAxisType { None, Row, Column }

    public enum DifficultyDirection
    {
        Unknown,
        Matched,
        TooEasy,
        TooHard,
        Stalled,
        InfrastructureFailure
    }

    public enum MissingProgressType
    {
        None,
        BasicSingle,
        LineRegionLock,
        GroupCapacity,
        ShallowContradiction,
        UnsupportedRules,
        Infrastructure
    }

    public sealed class R1LogicEvidence
    {
        public int StepIndex { get; }
        public HumanRuleType Rule { get; }
        public CellPosition TargetCell { get; }
        public IReadOnlyList<CellPosition> SourceCells { get; }
        public IReadOnlyList<CellPosition> AffectedCells { get; }
        public int RegionId { get; }
        public int Row { get; }
        public int Column { get; }
        public int CandidatesBefore { get; }
        public int CandidatesAfter { get; }
        public bool ForcedByRow => Rule == HumanRuleType.RowSingle;
        public bool ForcedByColumn => Rule == HumanRuleType.ColumnSingle;
        public bool ForcedByRegion => Rule == HumanRuleType.RegionSingle;

        internal R1LogicEvidence(
            HumanSolveStep step,
            int originalRegionId)
        {
            StepIndex = step.Index;
            Rule = step.Rule;
            TargetCell = step.Target;
            SourceCells = RegionLogicAnalyzer.SortCells(step.SourceCells);
            AffectedCells = RegionLogicAnalyzer.SortCells(step.AffectedCells);
            RegionId = originalRegionId;
            Row = step.Row;
            Column = step.Column;
            CandidatesBefore = step.OpenCandidatesBefore;
            CandidatesAfter = step.OpenCandidatesAfter;
        }
    }

    public sealed class R2LogicEvidence
    {
        public int StepIndex { get; }
        public HumanRuleType Rule { get; }
        public int RegionId { get; }
        public LogicAxisType AxisType { get; }
        public int AxisIndex { get; }
        public IReadOnlyList<CellPosition> CandidateCellsInRegion { get; }
        public IReadOnlyList<CellPosition> CandidateCellsEliminated { get; }
        public IReadOnlyList<CellPosition> TriggerCells { get; }

        internal R2LogicEvidence(
            HumanSolveStep step,
            int region,
            LogicAxisType axis,
            int axisIndex)
        {
            StepIndex = step.Index;
            Rule = step.Rule;
            RegionId = region;
            AxisType = axis;
            AxisIndex = axisIndex;
            CandidateCellsInRegion = RegionLogicAnalyzer.SortCells(
                step.SourceCells);
            CandidateCellsEliminated = RegionLogicAnalyzer.SortCells(
                step.CandidateChanges
                    .Where(change => !change.IsCandidate)
                    .Select(change => change.Cell));
            TriggerCells = RegionLogicAnalyzer.SortCells(step.SourceCells);
        }
    }

    public sealed class R3LogicEvidence
    {
        public int StepIndex { get; }
        public HumanRuleType Rule { get; }
        public IReadOnlyList<int> ParticipatingRegions { get; }
        public IReadOnlyList<int> ParticipatingRows { get; }
        public IReadOnlyList<int> ParticipatingColumns { get; }
        public IReadOnlyList<CellPosition> CandidateSetBefore { get; }
        public IReadOnlyList<CellPosition> CandidateSetAfter { get; }
        public IReadOnlyList<CellPosition> EliminatedCells { get; }

        internal R3LogicEvidence(
            HumanSolveStep step,
            int size,
            IReadOnlyList<int> regions)
        {
            StepIndex = step.Index;
            Rule = step.Rule;
            CandidateSetBefore = RegionLogicAnalyzer.SortCells(
                step.SourceCells.Concat(step.AffectedCells));
            EliminatedCells = RegionLogicAnalyzer.SortCells(
                step.CandidateChanges
                    .Where(change => !change.IsCandidate)
                    .Select(change => change.Cell));
            CandidateSetAfter = RegionLogicAnalyzer.SortCells(
                CandidateSetBefore.Where(cell => !RegionLogicAnalyzer.Contains(
                    EliminatedCells, cell)));
            var all = CandidateSetBefore.Concat(EliminatedCells).ToArray();
            ParticipatingRows = all.Select(cell => cell.Row)
                .Distinct().OrderBy(value => value).ToArray();
            ParticipatingColumns = all.Select(cell => cell.Col)
                .Distinct().OrderBy(value => value).ToArray();
            ParticipatingRegions = all
                .Select(cell => RegionLogicAnalyzer.RegionAt(
                    size, regions, cell))
                .Where(value => value >= 0)
                .Distinct().OrderBy(value => value).ToArray();
        }
    }

    public sealed class R4LogicEvidence
    {
        public int StepIndex { get; }
        public CellPosition AssumptionCell { get; }
        public int AssumptionDepth { get; }
        public IReadOnlyList<CellPosition> BranchStartState { get; }
        public IReadOnlyList<HumanSolveStep> DeterministicSteps { get; }
        public HumanContradictionKind ContradictionType { get; }
        public string ContradictionDetail { get; }
        public IReadOnlyList<CellPosition> ContradictionCells { get; }
        public IReadOnlyList<int> ContradictionRegions { get; }
        public IReadOnlyList<int> ContradictionRows { get; }
        public IReadOnlyList<int> ContradictionColumns { get; }
        public int ProofLength { get; }
        public CellPosition EliminatedMainlineCandidate { get; }

        internal R4LogicEvidence(
            HumanSolveStep step,
            ContradictionEvidence evidence,
            int size,
            IReadOnlyList<int> regions)
        {
            StepIndex = step?.Index ?? -1;
            AssumptionCell = evidence.AssumedCell;
            AssumptionDepth = evidence.AssumptionDepth;
            BranchStartState = RegionLogicAnalyzer.SortCells(
                evidence.BranchStartCandidates);
            DeterministicSteps = evidence.DeterministicSteps
                .OrderBy(value => value.Index).ToArray();
            ContradictionType = evidence.Kind;
            ContradictionDetail = evidence.Detail;
            ContradictionCells = RegionLogicAnalyzer.SortCells(
                evidence.AffectedCells.Concat(new[] { evidence.AssumedCell }));
            ContradictionRows = ContradictionCells.Select(cell => cell.Row)
                .Distinct().OrderBy(value => value).ToArray();
            ContradictionColumns = ContradictionCells.Select(cell => cell.Col)
                .Distinct().OrderBy(value => value).ToArray();
            ContradictionRegions = ContradictionCells
                .Select(cell => RegionLogicAnalyzer.RegionAt(
                    size, regions, cell))
                .Where(value => value >= 0)
                .Distinct().OrderBy(value => value).ToArray();
            ProofLength = evidence.TotalProofLength;
            EliminatedMainlineCandidate = step?.Target ?? evidence.AssumedCell;
        }
    }

    public sealed class FirstStallAnalysis
    {
        public IReadOnlyList<CellPosition> OpenCells { get; }
        public IReadOnlyList<CellPosition> CandidatesAtFirstStall => OpenCells;
        public IReadOnlyList<UnitCandidateGroup> UnresolvedRows { get; }
        public IReadOnlyList<UnitCandidateGroup> UnresolvedColumns { get; }
        public IReadOnlyList<UnitCandidateGroup> UnresolvedRegions { get; }
        public IReadOnlyList<UnitCandidateGroup> RowsWith2Candidates { get; }
        public IReadOnlyList<UnitCandidateGroup> ColumnsWith2Candidates { get; }
        public IReadOnlyList<UnitCandidateGroup> RegionsWith2Candidates { get; }
        public IReadOnlyList<UnitCandidateGroup> RowsWith3PlusCandidates { get; }
        public IReadOnlyList<UnitCandidateGroup> ColumnsWith3PlusCandidates { get; }
        public IReadOnlyList<UnitCandidateGroup> RegionsWith3PlusCandidates { get; }
        public IReadOnlyList<int> StallCriticalRegions { get; internal set; }
        public IReadOnlyList<CellPosition> StallCriticalCells { get; internal set; }

        internal FirstStallAnalysis(FirstStallSnapshot source)
        {
            OpenCells = RegionLogicAnalyzer.SortCells(source.OpenCandidates);
            UnresolvedRows = Copy(source.UnresolvedRows);
            UnresolvedColumns = Copy(source.UnresolvedColumns);
            UnresolvedRegions = Copy(source.UnresolvedRegions);
            RowsWith2Candidates = Filter(UnresolvedRows, 2, false);
            ColumnsWith2Candidates = Filter(UnresolvedColumns, 2, false);
            RegionsWith2Candidates = Filter(UnresolvedRegions, 2, false);
            RowsWith3PlusCandidates = Filter(UnresolvedRows, 3, true);
            ColumnsWith3PlusCandidates = Filter(UnresolvedColumns, 3, true);
            RegionsWith3PlusCandidates = Filter(UnresolvedRegions, 3, true);
            StallCriticalRegions = Array.Empty<int>();
            StallCriticalCells = Array.Empty<CellPosition>();
        }

        private static IReadOnlyList<UnitCandidateGroup> Copy(
            IReadOnlyList<UnitCandidateGroup> source) =>
            (source ?? Array.Empty<UnitCandidateGroup>())
            .OrderBy(group => group.UnitIndex).ToArray();

        private static IReadOnlyList<UnitCandidateGroup> Filter(
            IReadOnlyList<UnitCandidateGroup> source,
            int count,
            bool atLeast) => source
            .Where(group => atLeast
                ? group.Candidates.Count >= count
                : group.Candidates.Count == count)
            .ToArray();
    }

    public sealed class UnlockStepAnalysis
    {
        public int StepIndex { get; }
        public HumanRuleType UnlockRule { get; }
        public CellPosition UnlockTarget { get; }
        public IReadOnlyList<CellPosition> UnlockSourceCells { get; }
        public IReadOnlyList<CellPosition> UnlockAffectedCells { get; }
        public IReadOnlyList<int> UnlockRegionIds { get; }
        public IReadOnlyList<int> FollowUpStepsTriggered { get; }

        internal UnlockStepAnalysis(
            HumanSolveStep step,
            IReadOnlyList<int> followUps,
            int size,
            IReadOnlyList<int> regions)
        {
            StepIndex = step.Index;
            UnlockRule = step.Rule;
            UnlockTarget = step.Target;
            UnlockSourceCells = RegionLogicAnalyzer.SortCells(step.SourceCells);
            UnlockAffectedCells = RegionLogicAnalyzer.SortCells(step.AffectedCells);
            UnlockRegionIds = UnlockSourceCells.Concat(UnlockAffectedCells)
                .Append(step.Target)
                .Select(cell => RegionLogicAnalyzer.RegionAt(size, regions, cell))
                .Where(value => value >= 0).Distinct()
                .OrderBy(value => value).ToArray();
            FollowUpStepsTriggered = followUps.OrderBy(value => value).ToArray();
        }
    }

    public sealed class BlockingPointAnalysis
    {
        public int LastProgressStep { get; }
        public IReadOnlyList<int> UnresolvedRows { get; }
        public IReadOnlyList<int> UnresolvedColumns { get; }
        public IReadOnlyList<int> UnresolvedRegions { get; }
        public IReadOnlyList<int> HighAmbiguityRegions { get; }
        public IReadOnlyList<CellPosition> HighAmbiguityCells { get; }

        internal BlockingPointAnalysis(
            int lastProgressStep,
            FirstStallAnalysis stall)
        {
            LastProgressStep = lastProgressStep;
            UnresolvedRows = stall.UnresolvedRows
                .Select(group => group.UnitIndex).ToArray();
            UnresolvedColumns = stall.UnresolvedColumns
                .Select(group => group.UnitIndex).ToArray();
            UnresolvedRegions = stall.UnresolvedRegions
                .Select(group => group.UnitIndex).ToArray();
            HighAmbiguityRegions = stall.StallCriticalRegions;
            HighAmbiguityCells = stall.StallCriticalCells;
        }
    }

    public sealed class RegionLogicInfluence
    {
        public int RegionId { get; }
        public int R1StepCount { get; internal set; }
        public int R2StepCount { get; internal set; }
        public int R3StepCount { get; internal set; }
        public int R4StepCount { get; internal set; }
        public int UnlockContribution { get; internal set; }
        public int StallContribution { get; internal set; }
        public int TotalScore => R1StepCount + R2StepCount * 2 +
            R3StepCount * 3 + R4StepCount * 4 + UnlockContribution * 5 +
            StallContribution;

        internal RegionLogicInfluence(int regionId) => RegionId = regionId;
    }

    public sealed class CellLogicInfluence
    {
        public CellPosition Cell { get; }
        public int RegionId { get; }
        public int R1StepCount { get; internal set; }
        public int R2StepCount { get; internal set; }
        public int R3StepCount { get; internal set; }
        public int R4StepCount { get; internal set; }
        public int UnlockContribution { get; internal set; }
        public int StallContribution { get; internal set; }
        public int TotalScore => R1StepCount + R2StepCount * 2 +
            R3StepCount * 3 + R4StepCount * 4 + UnlockContribution * 5 +
            StallContribution;

        internal CellLogicInfluence(CellPosition cell, int region)
        {
            Cell = cell;
            RegionId = region;
        }
    }

    public sealed class DifficultyGapAnalysis
    {
        public DifficultyRank TargetDifficulty { get; }
        public DifficultyRank? CurrentActual { get; }
        public DifficultyDirection Direction { get; }
        public DifficultyRank? FirstUnsolvedTier { get; }
        public HumanRuleType? PrimaryEaseCause { get; }
        public int PrimaryStepIndex { get; }
        public MissingProgressType MissingProgressType { get; }
        public string Summary { get; }

        internal DifficultyGapAnalysis(
            DifficultyRank target,
            DifficultyRank? actual,
            DifficultyDirection direction,
            DifficultyRank? firstUnsolvedTier,
            HumanRuleType? primaryEaseCause,
            int primaryStepIndex,
            MissingProgressType missingProgress,
            string summary)
        {
            TargetDifficulty = target;
            CurrentActual = actual;
            Direction = direction;
            FirstUnsolvedTier = firstUnsolvedTier;
            PrimaryEaseCause = primaryEaseCause;
            PrimaryStepIndex = primaryStepIndex;
            MissingProgressType = missingProgress;
            Summary = summary ?? string.Empty;
        }
    }

    public sealed class RegionLogicAnalysis
    {
        public HumanSolveStatus SolveStatus { get; }
        public DifficultyRank? ActualDifficulty { get; }
        public HardestRequiredTechnique HardestRequiredTechnique { get; }
        public FirstStallAnalysis FirstStall { get; }
        public IReadOnlyList<R1LogicEvidence> R1Evidence { get; }
        public IReadOnlyList<R2LogicEvidence> R2Evidence { get; }
        public IReadOnlyList<R3LogicEvidence> R3Evidence { get; }
        public IReadOnlyList<R4LogicEvidence> R4Evidence { get; }
        public IReadOnlyList<int> CriticalRegions { get; }
        public IReadOnlyList<CellPosition> CriticalCells { get; }
        public IReadOnlyList<int> CriticalRows { get; }
        public IReadOnlyList<int> CriticalColumns { get; }
        public IReadOnlyList<UnlockStepAnalysis> UnlockSteps { get; }
        public IReadOnlyList<BlockingPointAnalysis> BlockingSteps { get; }
        public IReadOnlyList<RegionLogicInfluence> RegionInfluences { get; }
        public IReadOnlyList<CellLogicInfluence> CellInfluences { get; }
        public DifficultyDirection DifficultyDirection { get; }
        public DifficultyGapAnalysis DifficultyGap { get; }
        public int ExploredAssumptionCount { get; }
        public int SuccessfulAssumptionCount => R4Evidence.Count;
        public int R1StepCount => R1Evidence.Count;
        public int R1CriticalRegionCount => R1Evidence
            .Select(item => item.RegionId).Distinct().Count();
        public int R1CriticalCellCount => R1Evidence
            .SelectMany(item => item.SourceCells.Concat(item.AffectedCells)
                .Append(item.TargetCell))
            .Select(cell => (cell.Row, cell.Col)).Distinct().Count();

        internal RegionLogicAnalysis(
            HumanSolveStatus status,
            DifficultyRank? actual,
            HardestRequiredTechnique hardest,
            FirstStallAnalysis firstStall,
            IReadOnlyList<R1LogicEvidence> r1,
            IReadOnlyList<R2LogicEvidence> r2,
            IReadOnlyList<R3LogicEvidence> r3,
            IReadOnlyList<R4LogicEvidence> r4,
            IReadOnlyList<int> criticalRegions,
            IReadOnlyList<CellPosition> criticalCells,
            IReadOnlyList<int> criticalRows,
            IReadOnlyList<int> criticalColumns,
            IReadOnlyList<UnlockStepAnalysis> unlocks,
            IReadOnlyList<BlockingPointAnalysis> blocks,
            IReadOnlyList<RegionLogicInfluence> regionInfluences,
            IReadOnlyList<CellLogicInfluence> cellInfluences,
            DifficultyGapAnalysis gap,
            int exploredAssumptions)
        {
            SolveStatus = status;
            ActualDifficulty = actual;
            HardestRequiredTechnique = hardest;
            FirstStall = firstStall;
            R1Evidence = r1;
            R2Evidence = r2;
            R3Evidence = r3;
            R4Evidence = r4;
            CriticalRegions = criticalRegions;
            CriticalCells = criticalCells;
            CriticalRows = criticalRows;
            CriticalColumns = criticalColumns;
            UnlockSteps = unlocks;
            BlockingSteps = blocks;
            RegionInfluences = regionInfluences;
            CellInfluences = cellInfluences;
            DifficultyGap = gap;
            DifficultyDirection = gap.Direction;
            ExploredAssumptionCount = exploredAssumptions;
        }
    }

    public static class RegionLogicAnalyzer
    {
        public static RegionLogicAnalysis Analyze(
            int size,
            IReadOnlyList<int> regionIds,
            HumanSolveResult solve,
            DifficultyRank? targetDifficulty = null)
        {
            if (size <= 0 || regionIds == null ||
                regionIds.Count != size * size)
                throw new ArgumentException("Invalid board topology.");
            if (solve == null) throw new ArgumentNullException(nameof(solve));

            var trace = solve.Trace.OrderBy(step => step.Index).ToArray();
            var r1 = trace.Where(step => step.RuleTier == DifficultyRank.R1)
                .Select(step => new R1LogicEvidence(
                    step, RegionAt(size, regionIds, step.Target))).ToArray();
            var r2 = trace.Where(step => step.RuleTier == DifficultyRank.R2)
                .Select(step => BuildR2(step, size, regionIds)).ToArray();
            var r3 = trace.Where(step => step.RuleTier == DifficultyRank.R3)
                .Select(step => new R3LogicEvidence(step, size, regionIds))
                .ToArray();
            var r4 = BuildR4(trace, solve.Observability, size, regionIds);
            var stall = solve.Observability?.FirstStall == null
                ? null
                : new FirstStallAnalysis(solve.Observability.FirstStall);
            if (stall != null)
                RankStall(stall, trace, size, regionIds);
            var unlocks = BuildUnlocks(trace, size, regionIds);
            var influences = BuildInfluences(
                size, regionIds, r1, r2, r3, r4, unlocks, stall);
            var criticalRegions = influences.regions
                .Where(value => value.TotalScore > 0)
                .OrderByDescending(value => value.TotalScore)
                .ThenBy(value => value.RegionId)
                .Take(Math.Min(size, 8))
                .Select(value => value.RegionId).ToArray();
            var criticalCells = influences.cells
                .Where(value => value.TotalScore > 0)
                .OrderByDescending(value => value.TotalScore)
                .ThenBy(value => value.Cell.Row)
                .ThenBy(value => value.Cell.Col)
                .Take(Math.Min(size * 2, 16))
                .Select(value => value.Cell).ToArray();
            var criticalRows = criticalCells.Select(cell => cell.Row)
                .Distinct().OrderBy(value => value).ToArray();
            var criticalColumns = criticalCells.Select(cell => cell.Col)
                .Distinct().OrderBy(value => value).ToArray();
            var blocks = stall == null
                ? Array.Empty<BlockingPointAnalysis>()
                : new[] { new BlockingPointAnalysis(
                    trace.Length == 0 ? -1 : trace[^1].Index, stall) };
            var actual = solve.Status == HumanSolveStatus.Solved
                ? solve.ActualDifficulty
                : (DifficultyRank?)null;
            var gap = BuildGap(solve, actual, targetDifficulty, unlocks, trace);
            return new RegionLogicAnalysis(
                solve.Status, actual,
                solve.Observability?.HardestTechnique ?? InferHardest(trace),
                stall, r1, r2, r3, r4,
                criticalRegions, criticalCells, criticalRows, criticalColumns,
                unlocks, blocks, influences.regions, influences.cells,
                gap, solve.Observability?.SearchMetrics
                    ?.AttemptedAssumptionCount ?? 0);
        }

        private static R2LogicEvidence BuildR2(
            HumanSolveStep step,
            int size,
            IReadOnlyList<int> regions)
        {
            var sources = step.SourceCells.ToArray();
            var sameRow = sources.Length > 0 &&
                          sources.All(cell => cell.Row == sources[0].Row);
            var sameColumn = sources.Length > 0 &&
                             sources.All(cell => cell.Col == sources[0].Col);
            LogicAxisType axis;
            int index;
            if (sameRow)
            {
                axis = LogicAxisType.Row;
                index = sources[0].Row;
            }
            else if (sameColumn)
            {
                axis = LogicAxisType.Column;
                index = sources[0].Col;
            }
            else
            {
                var eliminated = step.AffectedCells.ToArray();
                var eliminatedRow = eliminated.Length > 0 &&
                    eliminated.All(cell => cell.Row == eliminated[0].Row);
                axis = eliminatedRow
                    ? LogicAxisType.Row
                    : LogicAxisType.Column;
                index = eliminated.Length == 0 ? -1 : eliminatedRow
                    ? eliminated[0].Row
                    : eliminated[0].Col;
            }
            var region = step.Region >= 0
                ? OriginalRegionId(step.Region, regions)
                : sources.Select(cell => RegionAt(size, regions, cell))
                    .FirstOrDefault(value => value >= 0);
            return new R2LogicEvidence(step, region, axis, index);
        }

        private static IReadOnlyList<R4LogicEvidence> BuildR4(
            IReadOnlyList<HumanSolveStep> trace,
            HumanSolverObservability observability,
            int size,
            IReadOnlyList<int> regions)
        {
            var steps = trace.Where(step =>
                    step.Rule == HumanRuleType.BoundedContradiction)
                .ToList();
            var result = new List<R4LogicEvidence>();
            foreach (var evidence in observability?.Contradictions ??
                     Array.Empty<ContradictionEvidence>())
            {
                var index = steps.FindIndex(step => SameCell(
                    step.Target, evidence.AssumedCell));
                HumanSolveStep step = null;
                if (index >= 0)
                {
                    step = steps[index];
                    steps.RemoveAt(index);
                }
                result.Add(new R4LogicEvidence(
                    step, evidence, size, regions));
            }
            return result.OrderBy(value => value.StepIndex)
                .ThenBy(value => value.AssumptionCell.Row)
                .ThenBy(value => value.AssumptionCell.Col).ToArray();
        }

        private static IReadOnlyList<UnlockStepAnalysis> BuildUnlocks(
            IReadOnlyList<HumanSolveStep> trace,
            int size,
            IReadOnlyList<int> regions)
        {
            var result = new List<UnlockStepAnalysis>();
            for (var i = 0; i < trace.Count; i++)
            {
                if (trace[i].RuleTier == DifficultyRank.R1) continue;
                var followUps = new List<int>();
                for (var next = i + 1; next < trace.Count &&
                     trace[next].RuleTier == DifficultyRank.R1; next++)
                    followUps.Add(trace[next].Index);
                if (followUps.Count > 0)
                    result.Add(new UnlockStepAnalysis(
                        trace[i], followUps, size, regions));
            }
            return result.OrderBy(value => value.StepIndex).ToArray();
        }

        private static void RankStall(
            FirstStallAnalysis stall,
            IReadOnlyList<HumanSolveStep> trace,
            int size,
            IReadOnlyList<int> regions)
        {
            var scores = stall.OpenCells.ToDictionary(
                cell => CellKey(size, cell), _ => 0);
            ScoreGroups(stall.UnresolvedRows);
            ScoreGroups(stall.UnresolvedColumns);
            ScoreGroups(stall.UnresolvedRegions);
            foreach (var step in trace.Skip(Math.Max(0, trace.Count - 3)))
            foreach (var cell in step.SourceCells.Concat(step.AffectedCells)
                         .Append(step.Target))
            {
                var key = CellKey(size, cell);
                if (scores.ContainsKey(key)) scores[key] += 2;
            }
            stall.StallCriticalCells = scores
                .OrderByDescending(pair => pair.Value)
                .ThenBy(pair => pair.Key)
                .Take(Math.Min(size * 2, 16))
                .Select(pair => new CellPosition(
                    pair.Key / size, pair.Key % size)).ToArray();
            stall.StallCriticalRegions = stall.StallCriticalCells
                .Select(cell => RegionAt(size, regions, cell))
                .Where(value => value >= 0)
                .GroupBy(value => value)
                .OrderByDescending(group => group.Count())
                .ThenBy(group => group.Key)
                .Select(group => group.Key)
                .Take(Math.Min(size, 8)).ToArray();

            void ScoreGroups(IReadOnlyList<UnitCandidateGroup> groups)
            {
                foreach (var group in groups)
                {
                    var score = group.Candidates.Count == 2 ? 3 : 1;
                    foreach (var cell in group.Candidates)
                    {
                        var key = CellKey(size, cell);
                        if (scores.ContainsKey(key)) scores[key] += score;
                    }
                }
            }
        }

        private static (
            IReadOnlyList<RegionLogicInfluence> regions,
            IReadOnlyList<CellLogicInfluence> cells) BuildInfluences(
            int size,
            IReadOnlyList<int> regionIds,
            IReadOnlyList<R1LogicEvidence> r1,
            IReadOnlyList<R2LogicEvidence> r2,
            IReadOnlyList<R3LogicEvidence> r3,
            IReadOnlyList<R4LogicEvidence> r4,
            IReadOnlyList<UnlockStepAnalysis> unlocks,
            FirstStallAnalysis stall)
        {
            var regionMap = regionIds.Distinct().OrderBy(value => value)
                .ToDictionary(value => value,
                    value => new RegionLogicInfluence(value));
            var cellMap = new Dictionary<int, CellLogicInfluence>();
            for (var index = 0; index < regionIds.Count; index++)
                cellMap[index] = new CellLogicInfluence(
                    new CellPosition(index / size, index % size),
                    regionIds[index]);

            foreach (var item in r1)
                AddTier(item.SourceCells.Concat(item.AffectedCells)
                    .Append(item.TargetCell), 1);
            foreach (var item in r2)
                AddTier(item.TriggerCells.Concat(
                    item.CandidateCellsEliminated), 2);
            foreach (var item in r3)
                AddTier(item.CandidateSetBefore.Concat(
                    item.EliminatedCells), 3);
            foreach (var item in r4)
                AddTier(item.ContradictionCells.Append(
                    item.AssumptionCell), 4);
            foreach (var unlock in unlocks)
            foreach (var cell in unlock.UnlockSourceCells
                         .Concat(unlock.UnlockAffectedCells)
                         .Append(unlock.UnlockTarget))
            {
                var key = CellKey(size, cell);
                if (!cellMap.TryGetValue(key, out var influence)) continue;
                influence.UnlockContribution++;
                if (regionMap.TryGetValue(
                        influence.RegionId, out var region))
                    region.UnlockContribution++;
            }
            if (stall != null)
            foreach (var cell in stall.StallCriticalCells)
            {
                var key = CellKey(size, cell);
                if (!cellMap.TryGetValue(key, out var influence)) continue;
                influence.StallContribution++;
                if (regionMap.TryGetValue(
                        influence.RegionId, out var region))
                    region.StallContribution++;
            }
            return (
                regionMap.Values.OrderBy(value => value.RegionId).ToArray(),
                cellMap.Values.OrderBy(value => value.Cell.Row)
                    .ThenBy(value => value.Cell.Col).ToArray());

            void AddTier(IEnumerable<CellPosition> cells, int tier)
            {
                var distinct = SortCells(cells);
                foreach (var cell in distinct)
                {
                    var key = CellKey(size, cell);
                    if (!cellMap.TryGetValue(key, out var influence)) continue;
                    Increment(influence, tier);
                    if (regionMap.TryGetValue(
                            influence.RegionId, out var region))
                        Increment(region, tier);
                }
            }
        }

        private static void Increment(CellLogicInfluence value, int tier)
        {
            if (tier == 1) value.R1StepCount++;
            else if (tier == 2) value.R2StepCount++;
            else if (tier == 3) value.R3StepCount++;
            else value.R4StepCount++;
        }

        private static void Increment(RegionLogicInfluence value, int tier)
        {
            if (tier == 1) value.R1StepCount++;
            else if (tier == 2) value.R2StepCount++;
            else if (tier == 3) value.R3StepCount++;
            else value.R4StepCount++;
        }

        private static DifficultyGapAnalysis BuildGap(
            HumanSolveResult solve,
            DifficultyRank? actual,
            DifficultyRank? target,
            IReadOnlyList<UnlockStepAnalysis> unlocks,
            IReadOnlyList<HumanSolveStep> trace)
        {
            var targetValue = target ?? actual ?? DifficultyRank.R1;
            if (HumanDifficultyEvaluator.IsInfrastructureFailure(solve.Status))
                return new DifficultyGapAnalysis(
                    targetValue, actual,
                    DifficultyDirection.InfrastructureFailure,
                    null, null, -1, MissingProgressType.Infrastructure,
                    solve.FailureDetail);
            if (!actual.HasValue)
                return new DifficultyGapAnalysis(
                    targetValue, null, DifficultyDirection.Stalled,
                    DifficultyRank.R1, null, -1,
                    MissingForTarget(targetValue),
                    "Human Solver stalled within the supported rules; " +
                    "see FirstStall and BlockingSteps.");
            if (!target.HasValue || actual.Value == target.Value)
                return new DifficultyGapAnalysis(
                    targetValue, actual, DifficultyDirection.Matched,
                    null, null, -1, MissingProgressType.None,
                    "Actual difficulty matches the comparison target.");
            if (actual.Value < target.Value)
            {
                var primary = unlocks.LastOrDefault();
                var rule = primary?.UnlockRule ?? trace.LastOrDefault()?.Rule;
                return new DifficultyGapAnalysis(
                    targetValue, actual, DifficultyDirection.TooEasy,
                    null, rule, primary?.StepIndex ??
                                trace.LastOrDefault()?.Index ?? -1,
                    MissingProgressType.None,
                    rule.HasValue
                        ? $"Solved at {actual.Value}; the final observed " +
                          $"unlock/progress mechanism is {rule.Value}."
                        : $"Solved at {actual.Value} without a higher-tier " +
                          "unlock mechanism.");
            }
            return new DifficultyGapAnalysis(
                targetValue, actual, DifficultyDirection.TooHard,
                DifficultyRank.R1, null, -1,
                MissingForTarget(targetValue),
                $"Requires {actual.Value}, above target {targetValue}; " +
                "see the first stall and higher-tier evidence.");
        }

        private static MissingProgressType MissingForTarget(
            DifficultyRank target) => target switch
            {
                DifficultyRank.R1 => MissingProgressType.BasicSingle,
                DifficultyRank.R2 => MissingProgressType.LineRegionLock,
                DifficultyRank.R3 => MissingProgressType.GroupCapacity,
                DifficultyRank.R4 => MissingProgressType.ShallowContradiction,
                _ => MissingProgressType.UnsupportedRules
            };

        private static HardestRequiredTechnique InferHardest(
            IReadOnlyList<HumanSolveStep> trace)
        {
            if (ReasoningDependencyAnalyzer.Analyze(trace).Qualifies(
                    HumanDifficultyEvaluationProfile.R4Thresholds))
                return HardestRequiredTechnique
                    .ChainedConstraintReasoning;
            if (trace.Any(step => step.AssumptionDepth >= 2))
                return HardestRequiredTechnique.AssumptionDepth2;
            if (trace.Any(step => step.Rule ==
                HumanRuleType.BoundedContradiction))
                return HardestRequiredTechnique.AssumptionDepth1;
            if (trace.Any(step => step.RuleTier == DifficultyRank.R3))
                return HardestRequiredTechnique.GroupCapacity;
            if (trace.Any(step => step.RuleTier == DifficultyRank.R2))
                return HardestRequiredTechnique.LineRegionLock;
            return trace.Count > 0
                ? HardestRequiredTechnique.BasicSingle
                : HardestRequiredTechnique.None;
        }

        internal static IReadOnlyList<CellPosition> SortCells(
            IEnumerable<CellPosition> cells) =>
            (cells ?? Array.Empty<CellPosition>())
            .GroupBy(cell => (cell.Row, cell.Col))
            .Select(group => group.First())
            .OrderBy(cell => cell.Row)
            .ThenBy(cell => cell.Col).ToArray();

        internal static bool Contains(
            IEnumerable<CellPosition> cells,
            CellPosition target) => cells.Any(cell => SameCell(cell, target));

        internal static int RegionAt(
            int size,
            IReadOnlyList<int> regions,
            CellPosition cell)
        {
            if (cell.Row < 0 || cell.Row >= size ||
                cell.Col < 0 || cell.Col >= size)
                return -1;
            return regions[cell.Row * size + cell.Col];
        }

        private static int OriginalRegionId(
            int normalizedRegion,
            IReadOnlyList<int> regions)
        {
            var ordered = new List<int>();
            foreach (var region in regions)
                if (!ordered.Contains(region)) ordered.Add(region);
            return normalizedRegion >= 0 && normalizedRegion < ordered.Count
                ? ordered[normalizedRegion]
                : normalizedRegion;
        }

        private static int CellKey(int size, CellPosition cell) =>
            cell.Row * size + cell.Col;

        private static bool SameCell(CellPosition left, CellPosition right) =>
            left.Row == right.Row && left.Col == right.Col;
    }

    public static class RegionLogicAnalysisFormatter
    {
        public static string ToDeterministicText(RegionLogicAnalysis value)
        {
            if (value == null) return "null";
            var builder = new StringBuilder();
            builder.Append("status=").Append(value.SolveStatus)
                .Append(";actual=").Append(value.ActualDifficulty?.ToString() ?? "-")
                .Append(";hardest=").Append(value.HardestRequiredTechnique)
                .Append(";direction=").Append(value.DifficultyDirection);
            AppendSteps(builder, "r1", value.R1Evidence.Select(item =>
                $"{item.StepIndex}:{item.Rule}:{Cell(item.TargetCell)}:{item.RegionId}:{item.CandidatesBefore}>{item.CandidatesAfter}"));
            AppendSteps(builder, "r2", value.R2Evidence.Select(item =>
                $"{item.StepIndex}:{item.Rule}:{item.RegionId}:{item.AxisType}{item.AxisIndex}:{Cells(item.CandidateCellsEliminated)}"));
            AppendSteps(builder, "r3", value.R3Evidence.Select(item =>
                $"{item.StepIndex}:{item.Rule}:r{Ints(item.ParticipatingRegions)}:x{Cells(item.EliminatedCells)}"));
            AppendSteps(builder, "r4", value.R4Evidence.Select(item =>
                $"{item.StepIndex}:{Cell(item.AssumptionCell)}:{item.AssumptionDepth}:{item.ContradictionType}:{item.ProofLength}"));
            AppendSteps(builder, "criticalRegions", value.CriticalRegions.Select(item => item.ToString()));
            AppendSteps(builder, "criticalCells", value.CriticalCells.Select(Cell));
            if (value.FirstStall != null)
                AppendSteps(builder, "stall", value.FirstStall.OpenCells.Select(Cell));
            AppendSteps(builder, "unlocks", value.UnlockSteps.Select(item =>
                $"{item.StepIndex}:{item.UnlockRule}:{Ints(item.FollowUpStepsTriggered)}"));
            builder.Append(";gap=").Append(value.DifficultyGap.Summary);
            return builder.ToString();
        }

        private static void AppendSteps(
            StringBuilder builder,
            string name,
            IEnumerable<string> values) => builder.Append(';')
            .Append(name).Append('=').Append(string.Join("|", values));

        private static string Cell(CellPosition cell) =>
            $"{cell.Row},{cell.Col}";
        private static string Cells(IEnumerable<CellPosition> cells) =>
            string.Join("/", cells.Select(Cell));
        private static string Ints(IEnumerable<int> values) =>
            string.Join(",", values);
    }
}
