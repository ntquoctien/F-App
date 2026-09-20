using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum RegionRepairIntentType
    {
        CreateBasicSingle,
        BreakBasicUnlock,
        CreateLineRegionLock,
        BreakLowerTierUnlock,
        CreateGroupCapacity,
        CreateShallowContradiction,
        RecoverR4Stall,
        CreateChainedConstraint
    }

    public enum RegionRepairEvidenceType
    {
        R1Step,
        R2Relation,
        R3Relation,
        R4Assumption,
        FirstStall,
        BlockingPoint,
        InfluenceMap,
        StructuralFallback,
        R4DependencyChain
    }

    public enum RepairExpectedDirection { Easier, Harder, RecoverProgress }

    public enum SolverGuidedRepairDecision
    {
        None,
        Proposed,
        Committed,
        RolledBack
    }

    public enum SolverGuidedRollbackReason
    {
        None,
        StructuralInvalid,
        TargetSolutionInvalid,
        LostUnique,
        NoLogicalProgress,
        EvaluationFailure
    }

    public enum LogicalProgressState
    {
        Invalid = 0,
        InfrastructureFailure = 1,
        R123Stalled = 10,
        R4ContradictionPartial = 20,
        SolvedR1 = 31,
        SolvedR2 = 32,
        SolvedR3 = 33,
        SolvedR4 = 34,
        SolvedR5 = 35,
        TargetMatched = 100
    }

    public readonly struct RegionRepairMove
    {
        public int CellIndex { get; }
        public int SourceRegion { get; }
        public int TargetRegion { get; }
        public CellPosition Cell { get; }

        public RegionRepairMove(
            int cellIndex, int sourceRegion, int targetRegion, int size)
        {
            CellIndex = cellIndex;
            SourceRegion = sourceRegion;
            TargetRegion = targetRegion;
            Cell = new CellPosition(cellIndex / size, cellIndex % size);
        }

        public override string ToString() =>
            $"({Cell.Row},{Cell.Col}) {SourceRegion}->{TargetRegion}";
    }

    public sealed class RegionRepairIntent
    {
        public RegionRepairIntentType Type { get; }
        public RegionRepairEvidenceType EvidenceType { get; }
        public RepairExpectedDirection ExpectedDirection { get; }
        public DifficultyRank TargetTier { get; }
        public IReadOnlyList<int> TargetRegions { get; }
        public IReadOnlyList<CellPosition> TargetCells { get; }
        public string Reason { get; }

        public RegionRepairIntent(
            RegionRepairIntentType type,
            RegionRepairEvidenceType evidenceType,
            RepairExpectedDirection expectedDirection,
            DifficultyRank targetTier,
            IEnumerable<int> targetRegions,
            IEnumerable<CellPosition> targetCells,
            string reason)
        {
            Type = type;
            EvidenceType = evidenceType;
            ExpectedDirection = expectedDirection;
            TargetTier = targetTier;
            TargetRegions = (targetRegions ?? Array.Empty<int>())
                .Distinct().OrderBy(value => value).ToArray();
            TargetCells = (targetCells ?? Array.Empty<CellPosition>())
                .GroupBy(value => (value.Row, value.Col))
                .Select(group => group.First())
                .OrderBy(value => value.Row).ThenBy(value => value.Col)
                .ToArray();
            Reason = reason ?? string.Empty;
        }
    }

    public sealed class SolverGuidedRepairPlan
    {
        public RegionRepairIntent Intent { get; }
        public IReadOnlyList<RegionRepairMove> Moves { get; }
        public IReadOnlyList<int> CandidateRegions { get; }
        public bool UsedBroadFallback { get; }
        public int TargetedCandidateCount { get; }
        public int BroadCandidateCount { get; }
        public int GuidanceScore { get; }

        public SolverGuidedRepairPlan(
            RegionRepairIntent intent,
            IEnumerable<RegionRepairMove> moves,
            IEnumerable<int> candidateRegions,
            bool usedBroadFallback,
            int targetedCandidateCount,
            int broadCandidateCount,
            int guidanceScore = 0)
        {
            Intent = intent;
            Moves = (moves ?? Array.Empty<RegionRepairMove>()).ToArray();
            CandidateRegions = (candidateRegions ?? Array.Empty<int>()).ToArray();
            UsedBroadFallback = usedBroadFallback;
            TargetedCandidateCount = targetedCandidateCount;
            BroadCandidateCount = broadCandidateCount;
            GuidanceScore = guidanceScore;
        }
    }

    public sealed class SolverGuidedRepairOutcome
    {
        public SolverGuidedRepairPlan Plan { get; }
        public SolverGuidedRepairDecision Decision { get; }
        public SolverGuidedRollbackReason RollbackReason { get; }
        public LogicalProgressState Before { get; }
        public LogicalProgressState After { get; }
        public bool UniqueAfter { get; }

        public SolverGuidedRepairOutcome(
            SolverGuidedRepairPlan plan,
            SolverGuidedRepairDecision decision,
            SolverGuidedRollbackReason rollbackReason,
            LogicalProgressState before,
            LogicalProgressState after,
            bool uniqueAfter)
        {
            Plan = plan;
            Decision = decision;
            RollbackReason = rollbackReason;
            Before = before;
            After = after;
            UniqueAfter = uniqueAfter;
        }
    }

    public static class RegionRepairIntentFactory
    {
        public static RegionRepairIntent Create(
            int size,
            IReadOnlyList<int> regions,
            HumanSolveResult solve,
            GenerationRequest request)
        {
            if (request == null || solve == null) return null;
            var analysis = RegionLogicAnalyzer.Analyze(
                size, regions, solve, request.TargetDifficulty);
            var target = request.TargetDifficulty;
            var actual = solve.Status == HumanSolveStatus.Solved
                ? solve.ActualDifficulty
                : (DifficultyRank?)null;
            var easier = actual.HasValue && actual.Value > target;
            var direction = easier
                ? RepairExpectedDirection.Easier
                : actual.HasValue
                    ? RepairExpectedDirection.Harder
                    : RepairExpectedDirection.RecoverProgress;

            RegionRepairIntentType type;
            RegionRepairEvidenceType evidence;
            string reason;
            if (!actual.HasValue && target == DifficultyRank.R4)
            {
                type = RegionRepairIntentType.RecoverR4Stall;
                evidence = analysis.FirstStall != null
                    ? RegionRepairEvidenceType.FirstStall
                    : RegionRepairEvidenceType.InfluenceMap;
                reason = "R4 stalled: target the first stall and dependency-chain boundary.";
            }
            else if (target == DifficultyRank.R1)
            {
                type = RegionRepairIntentType.CreateBasicSingle;
                evidence = analysis.FirstStall != null
                    ? RegionRepairEvidenceType.FirstStall
                    : RegionRepairEvidenceType.InfluenceMap;
                reason = "Create a forced row, column or region single near the lowest-candidate unit.";
            }
            else if (target == DifficultyRank.R2)
            {
                type = easier
                    ? RegionRepairIntentType.CreateLineRegionLock
                    : RegionRepairIntentType.BreakBasicUnlock;
                evidence = analysis.R2Evidence.Count > 0
                    ? RegionRepairEvidenceType.R2Relation
                    : RegionRepairEvidenceType.InfluenceMap;
                reason = "Shape a two-way line/region lock while avoiding an early R1 unlock.";
            }
            else if (target == DifficultyRank.R3)
            {
                type = easier
                    ? RegionRepairIntentType.CreateGroupCapacity
                    : RegionRepairIntentType.BreakLowerTierUnlock;
                evidence = analysis.R3Evidence.Count > 0
                    ? RegionRepairEvidenceType.R3Relation
                    : RegionRepairEvidenceType.InfluenceMap;
                reason = "Shape a multi-unit capacity relation while delaying lower-tier unlocks.";
            }
            else
            {
                type = RegionRepairIntentType.CreateChainedConstraint;
                evidence = solve.DependencyAnalysis.CriticalStepIds.Count > 0
                    ? RegionRepairEvidenceType.R4DependencyChain
                    : analysis.FirstStall != null
                        ? RegionRepairEvidenceType.FirstStall
                        : RegionRepairEvidenceType.InfluenceMap;
                reason = "Create dependent advanced deductions while preserving deterministic solve progress.";
            }

            var regionsByInfluence = analysis.RegionInfluences
                .OrderByDescending(item => Score(item, target))
                .ThenBy(item => item.RegionId)
                .Where(item => item.TotalScore > 0)
                .Select(item => item.RegionId);
            var cellsByInfluence = analysis.CellInfluences
                .OrderByDescending(item => Score(item, target))
                .ThenBy(item => item.Cell.Row)
                .ThenBy(item => item.Cell.Col)
                .Where(item => item.TotalScore > 0)
                .Select(item => item.Cell);
            var targetRegions = analysis.CriticalRegions
                .Concat(analysis.FirstStall?.StallCriticalRegions ?? Array.Empty<int>())
                .Concat(regionsByInfluence).Take(Math.Max(4, size));
            var targetCells = analysis.CriticalCells
                .Concat(solve.DependencyAnalysis.CriticalStepIds
                    .SelectMany(id => solve.Trace
                        .Where(step => step.Index == id)
                        .SelectMany(step => step.SourceCells.Concat(
                            step.AffectedCells))))
                .Concat(analysis.FirstStall?.StallCriticalCells ?? Array.Empty<CellPosition>())
                .Concat(cellsByInfluence).Take(Math.Max(8, size * 2));
            return new RegionRepairIntent(
                type, evidence, direction, target,
                targetRegions, targetCells, reason);
        }

        private static int Score(RegionLogicInfluence value, DifficultyRank tier) =>
            tier == DifficultyRank.R1 ? value.R1StepCount * 10 + value.StallContribution * 4 :
            tier == DifficultyRank.R2 ? value.R2StepCount * 10 + value.R1StepCount * 3 + value.UnlockContribution * 4 :
            tier == DifficultyRank.R3 ? value.R3StepCount * 12 + value.R2StepCount * 4 + value.UnlockContribution * 4 :
            value.R4StepCount * 15 + value.StallContribution * 6 + value.UnlockContribution * 2;

        private static int Score(CellLogicInfluence value, DifficultyRank tier) =>
            tier == DifficultyRank.R1 ? value.R1StepCount * 10 + value.StallContribution * 4 :
            tier == DifficultyRank.R2 ? value.R2StepCount * 10 + value.R1StepCount * 3 + value.UnlockContribution * 4 :
            tier == DifficultyRank.R3 ? value.R3StepCount * 12 + value.R2StepCount * 4 + value.UnlockContribution * 4 :
            value.R4StepCount * 15 + value.StallContribution * 6 + value.UnlockContribution * 2;
    }

    public static class SolverGuidedDifficultyRepair
    {
        private readonly struct RawMove
        {
            public readonly int Cell;
            public readonly int Source;
            public readonly int Target;
            public readonly int Influence;
            public readonly bool Targeted;

            public RawMove(int cell, int source, int target,
                int influence, bool targeted)
            {
                Cell = cell;
                Source = source;
                Target = target;
                Influence = influence;
                Targeted = targeted;
            }
        }

        public static bool TryCreatePlan(
            int size,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> targetSolution,
            HumanSolveResult solve,
            GenerationRequest request,
            int seed,
            int repairOrdinal,
            out SolverGuidedRepairPlan plan)
        {
            plan = null;
            if (size <= 0 || sourceRegions == null ||
                sourceRegions.Count != size * size || targetSolution == null ||
                targetSolution.Count != size || solve == null || request == null ||
                request.TargetDifficulty > DifficultyRank.R4)
                return false;
            var intent = RegionRepairIntentFactory.Create(
                size, sourceRegions, solve, request);
            if (intent == null) return false;
            var all = EnumerateRawMoves(size, sourceRegions, targetSolution, intent);
            var targeted = all.Where(move => move.Targeted).ToArray();
            var candidates = targeted.Length > 0 ? targeted : all.ToArray();
            var plans = BuildPlans(
                size, sourceRegions, targetSolution, intent, candidates,
                targeted.Length == 0, targeted.Length, all.Count - targeted.Length,
                seed);
            // Preserve the strongest proven Phase 1 trace-local move as the
            // first option when it lies inside the Phase 2 evidence target.
            // This is not a broad fallback: the move must touch the intent's
            // preferred cell/region set.
            if (TryCreateTraceBaselinePlan(
                    size, sourceRegions, targetSolution, solve, request,
                    seed, intent, targeted.Length, all.Count - targeted.Length,
                    out var traceBaseline))
            {
                plans.RemoveAll(item => item.CandidateRegions.SequenceEqual(
                    traceBaseline.CandidateRegions));
                plans.Insert(0, traceBaseline);
            }
            if (plans.Count == 0) return false;
            var ordinal = repairOrdinal == int.MinValue
                ? 0
                : Math.Abs(repairOrdinal);
            plan = plans[ordinal % plans.Count];
            return true;
        }

        private static bool TryCreateTraceBaselinePlan(
            int size,
            IReadOnlyList<int> source,
            IReadOnlyList<CellPosition> cats,
            HumanSolveResult solve,
            GenerationRequest request,
            int seed,
            RegionRepairIntent intent,
            int targetedCount,
            int broadCount,
            out SolverGuidedRepairPlan plan)
        {
            plan = null;
            if (!DifficultyGuidedRepair.TryRepair(
                    size, source, cats, solve, request, seed, 0,
                    out var candidate))
                return false;
            var changed = Enumerable.Range(0, source.Count)
                .Where(index => source[index] != candidate[index]).ToArray();
            if (changed.Length != 1) return false;
            var cell = changed[0];
            var position = new CellPosition(cell / size, cell % size);
            var touchesEvidence = intent.TargetCells.Any(value =>
                                      value.Row == position.Row &&
                                      value.Col == position.Col) ||
                                  intent.TargetRegions.Contains(source[cell]) ||
                                  intent.TargetRegions.Contains(candidate[cell]);
            if (!touchesEvidence) return false;
            plan = new SolverGuidedRepairPlan(
                intent,
                new[] { new RegionRepairMove(
                    cell, source[cell], candidate[cell], size) },
                candidate,
                false,
                targetedCount,
                broadCount,
                int.MaxValue);
            return true;
        }

        private static List<RawMove> EnumerateRawMoves(
            int size,
            IReadOnlyList<int> source,
            IReadOnlyList<CellPosition> cats,
            RegionRepairIntent intent)
        {
            var protectedCells = new HashSet<int>(cats.Select(
                cell => cell.Row * size + cell.Col));
            var targetCells = new HashSet<int>(intent.TargetCells.Select(
                cell => cell.Row * size + cell.Col));
            var targetCellRank = intent.TargetCells
                .Select((cell, index) => new
                {
                    Key = cell.Row * size + cell.Col,
                    Index = index
                })
                .GroupBy(item => item.Key)
                .ToDictionary(group => group.Key,
                    group => group.Min(item => item.Index));
            var targetRegions = new HashSet<int>(intent.TargetRegions);
            var result = new List<RawMove>();
            for (var cell = 0; cell < source.Count; cell++)
            {
                if (protectedCells.Contains(cell)) continue;
                var row = cell / size;
                var col = cell % size;
                var neighbours = new SortedSet<int>();
                Add(row - 1, col); Add(row + 1, col);
                Add(row, col - 1); Add(row, col + 1);
                foreach (var target in neighbours)
                {
                    var targeted = targetCells.Contains(cell) ||
                                   targetRegions.Contains(source[cell]) ||
                                   targetRegions.Contains(target);
                    var influence = targeted ? 1000 : 0;
                    influence += targetCellRank.TryGetValue(
                        cell, out var cellRank)
                        ? Math.Max(1, 10000 - cellRank * 100)
                        : 0;
                    influence += targetRegions.Contains(source[cell]) ? 100 : 0;
                    influence += targetRegions.Contains(target) ? 50 : 0;
                    result.Add(new RawMove(
                        cell, source[cell], target, influence, targeted));
                }

                void Add(int r, int c)
                {
                    if (r < 0 || r >= size || c < 0 || c >= size) return;
                    var region = source[r * size + c];
                    if (region != source[cell]) neighbours.Add(region);
                }
            }
            return result.OrderByDescending(move => move.Influence)
                .ThenBy(move => move.Cell)
                .ThenBy(move => move.Target).ToList();
        }

        private static List<SolverGuidedRepairPlan> BuildPlans(
            int size,
            IReadOnlyList<int> source,
            IReadOnlyList<CellPosition> cats,
            RegionRepairIntent intent,
            IReadOnlyList<RawMove> moves,
            bool fallback,
            int targetedCount,
            int broadCount,
            int seed)
        {
            const int maximumMoves = 32;
            const int maximumPlans = 96;
            var selected = moves.Take(maximumMoves).ToArray();
            var plans = new List<SolverGuidedRepairPlan>();
            foreach (var move in selected)
                AddPlan(new[] { move });
            // The intermediate topology is deliberately not committed or
            // evaluated. Only the complete A+B topology crosses the boundary.
            for (var first = 0; first < selected.Length && plans.Count < maximumPlans; first++)
            for (var second = first + 1; second < selected.Length && plans.Count < maximumPlans; second++)
            {
                if (selected[first].Cell == selected[second].Cell) continue;
                AddPlan(new[] { selected[first], selected[second] });
            }
            var ordered = plans
                .OrderByDescending(plan => plan.Moves.Sum(move =>
                    selected.FirstOrDefault(raw => raw.Cell == move.CellIndex &&
                        raw.Target == move.TargetRegion).Influence))
                .ThenByDescending(plan => plan.GuidanceScore)
                .ThenBy(plan => DeterministicRandom.DeriveSeed(
                    seed, plan.Moves.Aggregate(17, (value, move) =>
                        unchecked(value * 31 + move.CellIndex * 7 + move.TargetRegion))))
                .ThenBy(plan => plan.Moves[0].CellIndex).ToArray();
            var singles = ordered.Where(plan => plan.Moves.Count == 1)
                .ToArray();
            var pairs = ordered.Where(plan => plan.Moves.Count == 2)
                .ToArray();
            var interleaved = new List<SolverGuidedRepairPlan>(ordered.Length);
            var maximum = Math.Max(singles.Length, pairs.Length);
            for (var index = 0; index < maximum; index++)
            {
                if (index < singles.Length) interleaved.Add(singles[index]);
                if (index < pairs.Length) interleaved.Add(pairs[index]);
            }
            return interleaved;

            void AddPlan(IReadOnlyList<RawMove> sequence)
            {
                var candidate = source.ToArray();
                var applied = new List<RegionRepairMove>();
                foreach (var move in sequence)
                {
                    var sourceRegion = candidate[move.Cell];
                    if (sourceRegion == move.Target) return;
                    candidate[move.Cell] = move.Target;
                    applied.Add(new RegionRepairMove(
                        move.Cell, sourceRegion, move.Target, size));
                }
                if (!RegionTopology.AreAllRegionsConnected(size, candidate, size) ||
                    !UniquenessGuidedRepair.IsSolutionValidForRegions(
                        size, candidate, cats))
                    return;
                var signals = DifficultyStructureEstimator.Evaluate(
                    size, candidate);
                var hardScore = signals.CrossAxisRegions * 50 +
                                signals.EstimatedDependencyUnits * 8 +
                                signals.BoundaryEdges * 2 -
                                signals.SingletonRegions * 100 -
                                signals.LineConfinedRegions * 40 -
                                (int)signals.RegionSizeVariance;
                var directionScore = intent.ExpectedDirection ==
                    RepairExpectedDirection.Easier
                    ? -hardScore
                    : hardScore;
                var evidenceScore = sequence.Sum(move => move.Influence);
                plans.Add(new SolverGuidedRepairPlan(
                    intent, applied, candidate, fallback,
                    targetedCount, broadCount,
                    directionScore * 100 + evidenceScore));
            }
        }
    }

    public static class SolverGuidedLogicalProgressEvaluator
    {
        public static LogicalProgressState Evaluate(
            GenerationCandidateEvaluation value,
            GenerationRequest request)
        {
            if (value == null || request == null)
                return LogicalProgressState.Invalid;
            if (value.ExactCount?.Status != SolutionCountStatus.Unique)
                return LogicalProgressState.Invalid;
            var solve = value.HumanSolve;
            if (solve == null) return LogicalProgressState.Invalid;
            if (HumanDifficultyEvaluator.IsInfrastructureFailure(solve.Status))
                return LogicalProgressState.InfrastructureFailure;
            if (solve.Status != HumanSolveStatus.Solved)
                return LogicalProgressState.R123Stalled;
            if (DifficultyMatchPolicy.IsMatch(
                    solve.ActualDifficulty, request.TargetDifficulty,
                    request.DifficultyMatchMode,
                    request.MinimumDifficulty, request.MaximumDifficulty))
                return LogicalProgressState.TargetMatched;
            return solve.ActualDifficulty switch
            {
                DifficultyRank.R1 => LogicalProgressState.SolvedR1,
                DifficultyRank.R2 => LogicalProgressState.SolvedR2,
                DifficultyRank.R3 => LogicalProgressState.SolvedR3,
                DifficultyRank.R4 => LogicalProgressState.SolvedR4,
                DifficultyRank.R5 when request.TargetDifficulty == DifficultyRank.R4 =>
                    LogicalProgressState.R4ContradictionPartial,
                _ => LogicalProgressState.SolvedR5
            };
        }

        public static bool IsImprovement(
            GenerationCandidateEvaluation before,
            GenerationCandidateEvaluation after,
            GenerationRequest request,
            out LogicalProgressState beforeState,
            out LogicalProgressState afterState,
            out SolverGuidedRollbackReason rollbackReason)
        {
            beforeState = Evaluate(before, request);
            afterState = Evaluate(after, request);
            rollbackReason = SolverGuidedRollbackReason.None;
            if (after?.ExactCount?.Status != SolutionCountStatus.Unique)
            {
                rollbackReason = SolverGuidedRollbackReason.LostUnique;
                return false;
            }
            if (afterState == LogicalProgressState.Invalid)
            {
                rollbackReason = after?.Failure == GenerationFailureCode.StructuralInvalid
                    ? SolverGuidedRollbackReason.StructuralInvalid
                    : SolverGuidedRollbackReason.EvaluationFailure;
                return false;
            }
            var improved = Distance(after, request) < Distance(before, request);
            if (!improved)
                rollbackReason = SolverGuidedRollbackReason.NoLogicalProgress;
            return improved;
        }

        private static int Distance(
            GenerationCandidateEvaluation value,
            GenerationRequest request)
        {
            var state = Evaluate(value, request);
            if (state == LogicalProgressState.TargetMatched) return 0;
            var solve = value?.HumanSolve;
            if (solve?.Status == HumanSolveStatus.Solved)
            {
                var target = request.TargetDifficulty;
                return Math.Abs((int)solve.ActualDifficulty - (int)target) * 100 +
                       (solve.ActualDifficulty < target ? 10 : 20);
            }
            if (request.TargetDifficulty == DifficultyRank.R4 &&
                state == LogicalProgressState.R123Stalled)
                return 175;
            return 10000;
        }
    }

    public static class SolverGuidedRepairEligibility
    {
        public static bool IsEligible(
            GenerationCandidateEvaluation value,
            GenerationRequest request)
        {
            if (value?.ExactCount?.Status != SolutionCountStatus.Unique ||
                value.HumanSolve == null || request == null ||
                request.TargetDifficulty > DifficultyRank.R4)
                return false;
            switch (value.Failure)
            {
                case GenerationFailureCode.DifficultyMismatch:
                case GenerationFailureCode.DifficultyTooEasy:
                case GenerationFailureCode.DifficultyTooHard:
                case GenerationFailureCode.DifficultyOutOfRange:
                    return value.HumanSolve.Status == HumanSolveStatus.Solved;
                case GenerationFailureCode.HumanRulesStalled:
                case GenerationFailureCode.UnsolvedWithinSupportedRules:
                case GenerationFailureCode.NotHumanSolvable:
                    return request.TargetDifficulty == DifficultyRank.R4 &&
                           (value.HumanSolve.Status ==
                                HumanSolveStatus.StalledByAllowedRules ||
                            value.HumanSolve.Status ==
                                HumanSolveStatus.UnsolvedWithinSupportedRules);
                default:
                    return false;
            }
        }
    }
}
