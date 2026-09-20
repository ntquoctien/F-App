using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum R4OpeningArchetype
    {
        Unknown = 0,
        SingletonTrigger = 1,
        LockFirst = 2,
        SubsetFirst = 3,
        CapacityFirst = 4,
        CrossAxisFirst = 5,
        NoForcedStarter = 6
    }

    public enum R4ProductionQualityStatus
    {
        NotEvaluated = 0,
        Pass = 1,
        Fail = 2
    }

    public enum R4ProductionFailureReason
    {
        None = 0,
        NotR4 = 1,
        OpeningTooForced = 2,
        AdvancedChainTooWeak = 3,
        OneBreakthroughCollapse = 4,
        BlueprintDegenerated = 5,
        LogicParticipationTooLow = 6,
        TopologyQualityFailed = 7,
        AssumptionDetected = 8
    }

    public sealed class R4ProductionAnalysis
    {
        public static readonly R4ProductionAnalysis NotEvaluated = new(
            R4ProductionQualityStatus.NotEvaluated,
            R4ProductionFailureReason.None, string.Empty,
            R4OpeningArchetype.Unknown, 0, 0, 0, 0, 0f, 0f,
            false, string.Empty, string.Empty, string.Empty,
            0, 0, 0);

        public R4ProductionQualityStatus Status { get; }
        public R4ProductionFailureReason FailureReason { get; }
        public string FailureDetail { get; }
        public R4OpeningArchetype OpeningArchetype { get; }
        public int PreAdvancedForcedPlacementCount { get; }
        public int AdvancedDependencyDepth { get; }
        public int AdvancedBreakthroughCount { get; }
        public int PostBreakthroughForcedCascadeMax { get; }
        public float LogicParticipatingRegionRatio { get; }
        public float LargestRegionRatio { get; }
        public bool BlueprintDegenerated { get; }
        public string BlueprintDegenerationReason { get; }
        public string NormalizedLogicSignature { get; }
        public string AdvancedRuleSequence { get; }
        public int SubsetCount { get; }
        public int CapacityCount { get; }
        public int RegionLockCount { get; }

        public bool LogicValid => FailureReason !=
            R4ProductionFailureReason.NotR4 &&
            FailureReason != R4ProductionFailureReason.AssumptionDetected;

        public R4ProductionAnalysis(
            R4ProductionQualityStatus status,
            R4ProductionFailureReason failureReason,
            string failureDetail,
            R4OpeningArchetype openingArchetype,
            int preAdvancedForcedPlacementCount,
            int advancedDependencyDepth,
            int advancedBreakthroughCount,
            int postBreakthroughForcedCascadeMax,
            float logicParticipatingRegionRatio,
            float largestRegionRatio,
            bool blueprintDegenerated,
            string blueprintDegenerationReason,
            string normalizedLogicSignature,
            string advancedRuleSequence,
            int subsetCount,
            int capacityCount,
            int regionLockCount)
        {
            Status = status;
            FailureReason = failureReason;
            FailureDetail = failureDetail ?? string.Empty;
            OpeningArchetype = openingArchetype;
            PreAdvancedForcedPlacementCount =
                preAdvancedForcedPlacementCount;
            AdvancedDependencyDepth = advancedDependencyDepth;
            AdvancedBreakthroughCount = advancedBreakthroughCount;
            PostBreakthroughForcedCascadeMax =
                postBreakthroughForcedCascadeMax;
            LogicParticipatingRegionRatio = logicParticipatingRegionRatio;
            LargestRegionRatio = largestRegionRatio;
            BlueprintDegenerated = blueprintDegenerated;
            BlueprintDegenerationReason =
                blueprintDegenerationReason ?? string.Empty;
            NormalizedLogicSignature =
                normalizedLogicSignature ?? string.Empty;
            AdvancedRuleSequence = advancedRuleSequence ?? string.Empty;
            SubsetCount = subsetCount;
            CapacityCount = capacityCount;
            RegionLockCount = regionLockCount;
        }
    }

    public static class R4ProductionQualityPolicy
    {
        public const int Version = 1;
        public const int MaximumPreAdvancedForcedPlacements = 2;
        public const int MinimumAdvancedDependencyDepth = 2;
        public const int MinimumAdvancedBreakthroughs = 1;
        public const float MinimumLogicParticipatingRegionRatio = 0.20f;

        public static int MaximumPostBreakthroughCascade(int size) =>
            Math.Max(3, (int)Math.Ceiling(size * 0.60f));
    }

    public static class R4ProductionAnalyzer
    {
        public static R4ProductionAnalysis Analyze(
            int size,
            IReadOnlyList<int> regionIds,
            HumanSolveResult human,
            LogicBlueprintFamilyDefinition family = null)
        {
            if (size <= 0 || regionIds == null ||
                regionIds.Count != size * size || human == null)
                return R4ProductionAnalysis.NotEvaluated;

            var trace = human.Trace.OrderBy(step => step.Index).ToArray();
            var advanced = trace.Where(IsAdvanced).ToArray();
            var firstAdvancedIndex = advanced.Length == 0
                ? int.MaxValue : advanced[0].Index;
            var preAdvanced = trace.Count(step =>
                step.Index < firstAdvancedIndex && step.IsPlacement &&
                step.RuleTier == DifficultyRank.R1);
            var advancedDepth = CalculateAdvancedDepth(trace);
            CalculateBreakthroughs(trace, out var breakthroughs,
                out var maximumCascade);

            var participatingRegions = new SortedSet<int>();
            foreach (var step in advanced)
            {
                if (step.Region >= 0 && step.Region < size)
                    participatingRegions.Add(step.Region);
                AddRegions(step.SourceCells);
                AddRegions(step.AffectedCells);
                foreach (var change in step.CandidateChanges)
                    AddRegion(change.Cell);
            }

            var topology = RegionTopologyMetricsCalculator.Calculate(
                size, regionIds);
            var participation = topology.RegionCount <= 0 ? 0f :
                participatingRegions.Count / (float)topology.RegionCount;
            var largestRatio = topology.AverageRegionSize <= 0f ? 0f :
                topology.MaximumRegionSize / topology.AverageRegionSize;
            var opening = ResolveOpening(topology, preAdvanced, advanced);
            var subsetCount = trace.Count(step =>
                step.Rule == HumanRuleType.UnitSubsetLock);
            var capacityCount = trace.Count(step =>
                step.Rule == HumanRuleType.MultiUnitCapacity);
            var regionLockCount = trace.Count(step =>
                step.Rule == HumanRuleType.RegionLineLock ||
                step.Rule == HumanRuleType.LineRegionLock);
            var advancedSequence = string.Join(">", advanced.Select(step =>
                step.Rule + "@" + step.Axis));
            var degenerationReason = DetectDegeneration(
                family, advanced, advancedDepth, opening);
            var degenerated = !string.IsNullOrEmpty(degenerationReason);
            var signature = BuildNormalizedSignature(
                opening, advanced, trace, breakthroughs, maximumCascade);

            var reason = R4ProductionFailureReason.None;
            var detail = string.Empty;
            if (human.Status != HumanSolveStatus.Solved ||
                human.ActualDifficulty != DifficultyRank.R4)
            {
                reason = R4ProductionFailureReason.NotR4;
                detail = $"Human result is {human.Status}/{human.ActualDifficulty}.";
            }
            else if (human.Metrics.AssumptionCount != 0 ||
                     human.Metrics.MaximumAssumptionDepth != 0)
            {
                reason = R4ProductionFailureReason.AssumptionDetected;
                detail = "R4 used assumption or contradiction reasoning.";
            }
            else if (preAdvanced > R4ProductionQualityPolicy
                         .MaximumPreAdvancedForcedPlacements)
            {
                reason = R4ProductionFailureReason.OpeningTooForced;
                detail = $"Pre-advanced forced placements {preAdvanced} > " +
                         R4ProductionQualityPolicy
                             .MaximumPreAdvancedForcedPlacements + ".";
            }
            else if (advancedDepth < R4ProductionQualityPolicy
                         .MinimumAdvancedDependencyDepth ||
                     breakthroughs < R4ProductionQualityPolicy
                         .MinimumAdvancedBreakthroughs)
            {
                reason = R4ProductionFailureReason.AdvancedChainTooWeak;
                detail = $"Advanced depth/breakthroughs are " +
                         $"{advancedDepth}/{breakthroughs}.";
            }
            else if (breakthroughs == 1 && maximumCascade >
                     R4ProductionQualityPolicy
                         .MaximumPostBreakthroughCascade(size))
            {
                reason = R4ProductionFailureReason.OneBreakthroughCollapse;
                detail = $"One breakthrough opens {maximumCascade} " +
                         "consecutive forced placements.";
            }
            else if (degenerated)
            {
                reason = R4ProductionFailureReason.BlueprintDegenerated;
                detail = degenerationReason;
            }
            else if (participation < R4ProductionQualityPolicy
                         .MinimumLogicParticipatingRegionRatio)
            {
                reason = R4ProductionFailureReason.LogicParticipationTooLow;
                detail = $"Logic participation {participation:0.000} < " +
                         R4ProductionQualityPolicy
                             .MinimumLogicParticipatingRegionRatio
                             .ToString("0.000") + ".";
            }
            else
            {
                var topologyFailure = R4ProductionTopologyPolicy.Validate(
                    size, topology, out var topologyDetail);
                if (topologyFailure != LogicFirstFailureCode.None)
                {
                    reason = R4ProductionFailureReason
                        .TopologyQualityFailed;
                    detail = topologyDetail;
                }
            }

            return new R4ProductionAnalysis(
                reason == R4ProductionFailureReason.None
                    ? R4ProductionQualityStatus.Pass
                    : R4ProductionQualityStatus.Fail,
                reason, detail, opening, preAdvanced, advancedDepth,
                breakthroughs, maximumCascade, participation, largestRatio,
                degenerated, degenerationReason, signature,
                advancedSequence, subsetCount, capacityCount,
                regionLockCount);

            void AddRegions(IEnumerable<CellPosition> cells)
            {
                if (cells == null) return;
                foreach (var cell in cells) AddRegion(cell);
            }

            void AddRegion(CellPosition position)
            {
                if (position.Row < 0 || position.Row >= size ||
                    position.Col < 0 || position.Col >= size) return;
                var region = regionIds[position.Row * size + position.Col];
                if (region >= 0 && region < size)
                    participatingRegions.Add(region);
            }
        }

        private static bool IsAdvanced(HumanSolveStep step) =>
            step.RuleTier == DifficultyRank.R2 ||
            step.RuleTier == DifficultyRank.R3;

        private static int CalculateAdvancedDepth(
            IReadOnlyList<HumanSolveStep> trace)
        {
            var byId = trace.ToDictionary(step => step.Index);
            var memo = new Dictionary<int, int>();
            var visiting = new HashSet<int>();
            return trace.Where(IsAdvanced)
                .Select(Depth).DefaultIfEmpty(0).Max();

            int Depth(HumanSolveStep step)
            {
                if (memo.TryGetValue(step.Index, out var known)) return known;
                if (!visiting.Add(step.Index)) return 0;
                var parentDepth = step.ParentStepIds
                    .Where(byId.ContainsKey)
                    .Select(id => NearestAdvancedDepth(byId[id]))
                    .DefaultIfEmpty(0).Max();
                visiting.Remove(step.Index);
                var value = parentDepth + 1;
                memo[step.Index] = value;
                return value;
            }

            int NearestAdvancedDepth(HumanSolveStep step)
            {
                if (IsAdvanced(step)) return Depth(step);
                return step.ParentStepIds.Where(byId.ContainsKey)
                    .Select(id => NearestAdvancedDepth(byId[id]))
                    .DefaultIfEmpty(0).Max();
            }
        }

        private static void CalculateBreakthroughs(
            IReadOnlyList<HumanSolveStep> trace,
            out int breakthroughs,
            out int maximumCascade)
        {
            breakthroughs = 0;
            maximumCascade = 0;
            var advancedPending = false;
            var cascade = 0;
            foreach (var step in trace.OrderBy(value => value.Index))
            {
                if (IsAdvanced(step))
                {
                    maximumCascade = Math.Max(maximumCascade, cascade);
                    cascade = 0;
                    advancedPending = true;
                    continue;
                }
                if (!step.IsPlacement ||
                    step.RuleTier != DifficultyRank.R1) continue;
                if (advancedPending)
                {
                    breakthroughs++;
                    advancedPending = false;
                    cascade = 1;
                }
                else if (breakthroughs > 0)
                    cascade++;
            }
            maximumCascade = Math.Max(maximumCascade, cascade);
        }

        private static R4OpeningArchetype ResolveOpening(
            RegionTopologyMetrics topology,
            int preAdvanced,
            IReadOnlyList<HumanSolveStep> advanced)
        {
            if (preAdvanced > 0 && topology.SingletonRegionCount > 0)
                return R4OpeningArchetype.SingletonTrigger;
            if (advanced.Count == 0)
                return preAdvanced == 0
                    ? R4OpeningArchetype.NoForcedStarter
                    : R4OpeningArchetype.Unknown;
            var first = advanced[0];
            if (first.Rule == HumanRuleType.MultiUnitCapacity)
                return R4OpeningArchetype.CapacityFirst;
            if (first.Rule == HumanRuleType.UnitSubsetLock)
                return R4OpeningArchetype.SubsetFirst;
            if (first.Axis == ReasoningAxis.Mixed)
                return R4OpeningArchetype.CrossAxisFirst;
            return first.Rule is HumanRuleType.RegionLineLock or
                    HumanRuleType.LineRegionLock
                ? R4OpeningArchetype.LockFirst
                : R4OpeningArchetype.NoForcedStarter;
        }

        private static string DetectDegeneration(
            LogicBlueprintFamilyDefinition family,
            IReadOnlyList<HumanSolveStep> advanced,
            int advancedDepth,
            R4OpeningArchetype actualOpening)
        {
            if (family == null) return string.Empty;
            if (family.ForbiddenDegenerationPatterns.Contains(
                    "singleton-opening") && actualOpening ==
                R4OpeningArchetype.SingletonTrigger)
                return "Blueprint forbids a singleton opening.";
            foreach (var technique in family.RequiredTechniques)
                if (!Contains(technique))
                    return $"Required technique {technique} is absent.";
            if (family.RequiredDependencyPattern.Length > 0 &&
                advancedDepth < 2)
                return "Required dependency pattern collapsed.";
            if (family.OpeningArchetype != R4OpeningArchetype.Unknown &&
                family.OpeningArchetype != actualOpening)
                return $"Opening {actualOpening} does not match intended " +
                       family.OpeningArchetype + ".";
            return string.Empty;

            bool Contains(LogicTechnique technique) => technique switch
            {
                LogicTechnique.RegionLineLock => advanced.Any(step =>
                    step.Rule == HumanRuleType.RegionLineLock),
                LogicTechnique.LineRegionLock => advanced.Any(step =>
                    step.Rule == HumanRuleType.LineRegionLock),
                LogicTechnique.UnitSubsetLock => advanced.Any(step =>
                    step.Rule == HumanRuleType.UnitSubsetLock),
                LogicTechnique.MultiUnitCapacity => advanced.Any(step =>
                    step.Rule == HumanRuleType.MultiUnitCapacity),
                LogicTechnique.ChainedConstraintReasoning =>
                    advancedDepth >= 2 && advanced.Count >= 2,
                _ => true
            };
        }

        private static string BuildNormalizedSignature(
            R4OpeningArchetype opening,
            IReadOnlyList<HumanSolveStep> advanced,
            IReadOnlyList<HumanSolveStep> trace,
            int breakthroughs,
            int cascade)
        {
            var byId = trace.ToDictionary(step => step.Index);
            var advancedIds = advanced.Select(step => step.Index)
                .ToHashSet();
            var sequence = string.Join(",", advanced.Select(step =>
                $"{step.Rule}:{step.Axis}"));
            var edges = new List<string>();
            for (var child = 0; child < advanced.Count; child++)
            {
                var parents = FindAdvancedAncestors(advanced[child])
                    .Select(parent => Array.FindIndex(
                        advanced.ToArray(), value => value.Index == parent))
                    .Where(index => index >= 0)
                    .Distinct().OrderBy(index => index);
                edges.AddRange(parents.Select(parent =>
                    parent + ">" + child));
            }
            return $"{opening}|{sequence}|{string.Join(",", edges)}|" +
                   $"B{breakthroughs}|C{cascade}";

            IEnumerable<int> FindAdvancedAncestors(HumanSolveStep step)
            {
                var found = new SortedSet<int>();
                var queue = new Queue<int>(step.ParentStepIds);
                var visited = new HashSet<int>();
                while (queue.Count > 0)
                {
                    var id = queue.Dequeue();
                    if (!visited.Add(id) || !byId.TryGetValue(id,
                            out var parent)) continue;
                    if (advancedIds.Contains(id)) found.Add(id);
                    else
                        foreach (var ancestor in parent.ParentStepIds)
                            queue.Enqueue(ancestor);
                }
                return found;
            }
        }
    }
}
