using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum RegionConstructionMode
    {
        Legacy,
        DifficultyGuided,
        TemplateBypass
    }

    public readonly struct RegionFrontierCandidate
    {
        public int RegionId { get; }
        public int CellIndex { get; }

        public RegionFrontierCandidate(int regionId, int cellIndex)
        {
            RegionId = regionId;
            CellIndex = cellIndex;
        }
    }

    public readonly struct DifficultyConstructionRecipe
    {
        public const int ScoreLimit = 10000;
        public const int WeightBasis = 100;

        public DifficultyRank Tier { get; }
        public int GeometryWeight { get; }
        public int ForcedMoveWeight { get; }
        public int LineLockWeight { get; }
        public int MultiUnitWeight { get; }
        public int AmbiguityWeight { get; }
        public int StallWeight { get; }
        public int RiskWeight { get; }

        public DifficultyConstructionRecipe(
            DifficultyRank tier,
            int geometryWeight,
            int forcedMoveWeight,
            int lineLockWeight,
            int multiUnitWeight,
            int ambiguityWeight,
            int stallWeight,
            int riskWeight)
        {
            Tier = tier;
            GeometryWeight = geometryWeight;
            ForcedMoveWeight = forcedMoveWeight;
            LineLockWeight = lineLockWeight;
            MultiUnitWeight = multiUnitWeight;
            AmbiguityWeight = ambiguityWeight;
            StallWeight = stallWeight;
            RiskWeight = riskWeight;
        }

        public static DifficultyConstructionRecipe ForTier(
            DifficultyRank tier) => tier switch
            {
                DifficultyRank.R1 => new(
                    tier, 100, 180, -40, -100, -90, -60, 120),
                DifficultyRank.R2 => new(
                    tier, 85, -80, 190, 25, 20, 25, 105),
                DifficultyRank.R3 => new(
                    tier, 75, -90, 45, 220, 55, 75, 100),
                DifficultyRank.R4 => new(
                    tier, 70, -130, -45, 55, 180, 190, 125),
                _ => new(tier, 100, 0, 0, 0, 0, 0, 100)
            };

        public bool IsDistinctFrom(DifficultyConstructionRecipe other) =>
            GeometryWeight != other.GeometryWeight ||
            ForcedMoveWeight != other.ForcedMoveWeight ||
            LineLockWeight != other.LineLockWeight ||
            MultiUnitWeight != other.MultiUnitWeight ||
            AmbiguityWeight != other.AmbiguityWeight ||
            StallWeight != other.StallWeight ||
            RiskWeight != other.RiskWeight;
    }

    public readonly struct RegionConstructionLogicSignals
    {
        public int ForcedOpportunity { get; }
        public int LineLockOpportunity { get; }
        public int MultiUnitOpportunity { get; }
        public int Ambiguity { get; }
        public int StallOpportunity { get; }
        public int Risk { get; }
        public int ContradictionPotential { get; }

        public RegionConstructionLogicSignals(
            int forced, int lineLock, int multiUnit,
            int ambiguity, int stall, int risk,
            int contradictionPotential = 0)
        {
            ForcedOpportunity = forced;
            LineLockOpportunity = lineLock;
            MultiUnitOpportunity = multiUnit;
            Ambiguity = ambiguity;
            StallOpportunity = stall;
            Risk = risk;
            ContradictionPotential = contradictionPotential;
        }
    }

    public readonly struct RegionConstructionCandidateScore
    {
        public int GeometryScore { get; }
        public int LogicScore { get; }
        public int RiskScore { get; }
        public int FinalScore { get; }
        public RegionConstructionLogicSignals Signals { get; }

        public RegionConstructionCandidateScore(
            int geometry, int logic, int risk, int final,
            RegionConstructionLogicSignals signals)
        {
            GeometryScore = geometry;
            LogicScore = logic;
            RiskScore = risk;
            FinalScore = final;
            Signals = signals;
        }
    }

    public sealed class RegionConstructionTraceStep
    {
        public int Step { get; }
        public int RegionId { get; }
        public CellPosition SelectedCell { get; }
        public int BaseStrategyScore { get; }
        public int DifficultyLogicScore { get; }
        public int RiskScore { get; }
        public int FinalScore { get; }
        public string WhySelected { get; }

        public RegionConstructionTraceStep(
            int step, int regionId, CellPosition cell,
            RegionConstructionCandidateScore score, string why)
        {
            Step = step;
            RegionId = regionId;
            SelectedCell = cell;
            BaseStrategyScore = score.GeometryScore;
            DifficultyLogicScore = score.LogicScore;
            RiskScore = score.RiskScore;
            FinalScore = score.FinalScore;
            WhySelected = why ?? string.Empty;
        }
    }

    public sealed class RegionConstructionDiagnostics
    {
        public RegionConstructionMode Mode { get; }
        public DifficultyConstructionRecipe Recipe { get; }
        public int GeometryScoreTotal { get; internal set; }
        public int LogicScoreTotal { get; internal set; }
        public int RiskScoreTotal { get; internal set; }
        public int ForcedOpportunityCount { get; internal set; }
        public int LineLockOpportunityCount { get; internal set; }
        public int MultiUnitOpportunityCount { get; internal set; }
        public int AmbiguityEstimate { get; internal set; }
        public int ProbeCount { get; internal set; }
        public DifficultyConstructionEvidence Evidence { get; internal set; }
        public RegionGenerationAlgorithmVersion AlgorithmVersion { get; }
        public bool LegacyFallbackUsed { get; internal set; }
        public IReadOnlyList<RegionConstructionTraceStep> Trace { get; }

        internal RegionConstructionDiagnostics(
            RegionConstructionMode mode,
            DifficultyConstructionRecipe recipe,
            List<RegionConstructionTraceStep> trace)
        {
            Mode = mode;
            Recipe = recipe;
            AlgorithmVersion = mode == RegionConstructionMode.Legacy
                ? RegionGenerationAlgorithmVersion.Legacy
                : mode == RegionConstructionMode.TemplateBypass
                    ? RegionGenerationAlgorithmVersion.DifficultyGuidedV1
                    : ProductionGenerationPolicy.AlgorithmVersion;
            Trace = trace ?? (IReadOnlyList<RegionConstructionTraceStep>)
                Array.Empty<RegionConstructionTraceStep>();
        }
    }

    public sealed class RegionConstructionState
    {
        private readonly int size;
        private readonly int[,] rowCounts;
        private readonly int[,] columnCounts;
        private readonly bool[] checkpointReached = new bool[3];

        public int[] CurrentRegionSizes { get; }
        public int[] RowSpanByRegion { get; }
        public int[] ColumnSpanByRegion { get; }
        public int AssignedCellCount { get; private set; }
        public int ForcedOpportunityCount { get; internal set; }
        public int LineLockOpportunityCount { get; internal set; }
        public int MultiUnitOpportunityCount { get; internal set; }
        public int AmbiguityEstimate { get; internal set; }
        public int LogicFeedbackBias { get; private set; }
        public int ProbeCount { get; private set; }
        public DifficultyConstructionFeedback SearchFeedback { get; }
        public bool NextAssignmentIsProbeCheckpoint
        {
            get
            {
                var total = size * size;
                var next = AssignedCellCount + 1;
                return (!checkpointReached[0] &&
                        next >= (total + 3) / 4) ||
                       (!checkpointReached[1] &&
                        next >= (total + 1) / 2) ||
                       (!checkpointReached[2] &&
                        next >= (total * 3 + 3) / 4);
            }
        }

        public RegionConstructionState(
            int size,
            IReadOnlyList<int> regions,
            DifficultyConstructionFeedback searchFeedback = null)
        {
            this.size = size;
            SearchFeedback = searchFeedback;
            CurrentRegionSizes = new int[size];
            RowSpanByRegion = new int[size];
            ColumnSpanByRegion = new int[size];
            rowCounts = new int[size, size];
            columnCounts = new int[size, size];
            for (var cell = 0; cell < regions.Count; cell++)
                if (regions[cell] >= 0)
                    Apply(regions[cell], cell, false, DifficultyRank.R1);
        }

        public bool HasRow(int region, int row) =>
            rowCounts[region, row] > 0;

        public bool HasColumn(int region, int column) =>
            columnCounts[region, column] > 0;

        public void Apply(
            int region, int cell, bool probe, DifficultyRank target)
        {
            var row = cell / size;
            var column = cell % size;
            CurrentRegionSizes[region]++;
            AssignedCellCount++;
            if (rowCounts[region, row]++ == 0)
                RowSpanByRegion[region]++;
            if (columnCounts[region, column]++ == 0)
                ColumnSpanByRegion[region]++;
            if (probe) ProbeIfNeeded(target);
        }

        private void ProbeIfNeeded(DifficultyRank target)
        {
            var total = size * size;
            var thresholds = new[]
            {
                (total + 3) / 4,
                (total + 1) / 2,
                (total * 3 + 3) / 4
            };
            for (var index = 0; index < thresholds.Length; index++)
            {
                if (checkpointReached[index] ||
                    AssignedCellCount < thresholds[index]) continue;
                checkpointReached[index] = true;
                ProbeCount++;
                var simpleDominance = ForcedOpportunityCount * 2 -
                                      MultiUnitOpportunityCount;
                LogicFeedbackBias = target == DifficultyRank.R1
                    ? Clamp(simpleDominance * 40)
                    : target == DifficultyRank.R2
                        ? Clamp((LineLockOpportunityCount -
                                 ForcedOpportunityCount) * 35)
                        : target == DifficultyRank.R3
                            ? Clamp((MultiUnitOpportunityCount -
                                     ForcedOpportunityCount) * 40)
                            : Clamp((AmbiguityEstimate -
                                     ForcedOpportunityCount) * 30);
            }
        }

        public static RegionConstructionState Recompute(
            int size, IReadOnlyList<int> regions) => new(size, regions);

        private static int Clamp(int value) => Math.Max(
            -DifficultyConstructionRecipe.ScoreLimit,
            Math.Min(DifficultyConstructionRecipe.ScoreLimit, value));
    }

    public static class RegionConstructionLogicEvaluator
    {
        public static RegionConstructionLogicSignals Evaluate(
            int size,
            IReadOnlyList<int> regions,
            IReadOnlyList<RegionFrontierCandidate> frontier,
            RegionConstructionState state,
            RegionFrontierCandidate candidate)
        {
            var region = candidate.RegionId;
            var row = candidate.CellIndex / size;
            var column = candidate.CellIndex % size;
            var regionFrontier = frontier.Count(value =>
                value.RegionId == region);
            var forced = Normalize(3 - Math.Min(3, regionFrontier));
            var keepsRow = state.HasRow(region, row);
            var keepsColumn = state.HasColumn(region, column);
            var confined = state.RowSpanByRegion[region] <= 1 ||
                           state.ColumnSpanByRegion[region] <= 1;
            var lineLock = Normalize(
                (confined ? 2 : 0) + (keepsRow || keepsColumn ? 1 : 0));
            var overlappingRegions = frontier
                .Where(value => value.CellIndex / size == row ||
                                value.CellIndex % size == column)
                .Select(value => value.RegionId).Distinct().Count();
            var multiUnit = Normalize(Math.Min(4,
                Math.Max(0, overlappingRegions - 1)));
            var span = state.RowSpanByRegion[region] +
                       state.ColumnSpanByRegion[region];
            var ambiguity = Normalize(Math.Min(4,
                regionFrontier / 2 + Math.Max(0, span - 2)));
            var stall = Normalize(Math.Min(4,
                ambiguity / 2500 + multiUnit / 2500));
            var mean = state.AssignedCellCount / Math.Max(1, size);
            var imbalance = Math.Abs(
                state.CurrentRegionSizes[region] + 1 - mean);
            var risk = Normalize(Math.Min(4,
                imbalance + (regionFrontier > size ? 2 : 0)));
            var nearCapacity = Math.Max(0,
                3 - Math.Min(3, regionFrontier));
            var overlapDensity = Math.Min(4,
                overlappingRegions * 4 / Math.Max(1, size));
            var contradiction = Normalize(Math.Min(4,
                nearCapacity + overlapDensity +
                (ambiguity >= 500 && ambiguity <= 750 ? 1 : 0)));
            return new RegionConstructionLogicSignals(
                forced, lineLock, multiUnit, ambiguity, stall, risk,
                contradiction);
        }

        // Local proxies intentionally occupy 0..1000. The weighted logic
        // aggregate can influence close geometry choices but cannot erase a
        // large structural/strategy advantage by scale alone.
        private static int Normalize(int zeroToFour) => Math.Max(0,
            Math.Min(4, zeroToFour)) * 250;
    }

    public static class DifficultyGuidedRegionConstructor
    {
        public static RegionFrontierCandidate Select(
            int step,
            int size,
            IReadOnlyList<int> regions,
            IReadOnlyList<RegionFrontierCandidate> frontier,
            RegionConstructionState state,
            RegionStrategy strategy,
            DifficultyConstructionRecipe recipe,
            int deterministicNoiseSeed,
            RegionConstructionDiagnostics diagnostics,
            List<RegionConstructionTraceStep> trace,
            RegionFrontierCandidate? baseline = null,
            int minimumOverrideDelta = 0)
        {
            var unique = frontier.GroupBy(value =>
                    (value.RegionId, value.CellIndex))
                .Select(group => group.First())
                .OrderBy(value => value.CellIndex)
                .ThenBy(value => value.RegionId).ToArray();
            var best = unique[0];
            var bestScore = Score(
                size, regions, unique, state, best,
                strategy, recipe, deterministicNoiseSeed, step);
            for (var index = 1; index < unique.Length; index++)
            {
                var score = Score(
                    size, regions, unique, state, unique[index],
                    strategy, recipe, deterministicNoiseSeed, step);
                if (score.FinalScore > bestScore.FinalScore)
                {
                    best = unique[index];
                    bestScore = score;
                }
            }
            if (baseline.HasValue)
            {
                var baselineValue = baseline.Value;
                var baselineScore = Score(
                    size, regions, unique, state, baselineValue,
                    strategy, recipe, deterministicNoiseSeed, step);
                if (bestScore.FinalScore - baselineScore.FinalScore <
                    minimumOverrideDelta)
                {
                    best = baselineValue;
                    bestScore = baselineScore;
                }
            }
            diagnostics.GeometryScoreTotal += bestScore.GeometryScore;
            diagnostics.LogicScoreTotal += bestScore.LogicScore;
            diagnostics.RiskScoreTotal += bestScore.RiskScore;
            diagnostics.ForcedOpportunityCount +=
                bestScore.Signals.ForcedOpportunity > 0 ? 1 : 0;
            diagnostics.LineLockOpportunityCount +=
                bestScore.Signals.LineLockOpportunity > 0 ? 1 : 0;
            diagnostics.MultiUnitOpportunityCount +=
                bestScore.Signals.MultiUnitOpportunity > 0 ? 1 : 0;
            diagnostics.AmbiguityEstimate =
                bestScore.Signals.Ambiguity;
            diagnostics.Evidence = DifficultyConstructionEvidence.FromSignals(
                recipe.Tier, bestScore.Signals);
            if (trace != null)
                trace.Add(new RegionConstructionTraceStep(
                    step, best.RegionId,
                    new CellPosition(
                        best.CellIndex / size, best.CellIndex % size),
                    bestScore,
                    $"{recipe.Tier}: geometry + local logic - risk; " +
                    $"forced={bestScore.Signals.ForcedOpportunity}, " +
                    $"line={bestScore.Signals.LineLockOpportunity}, " +
                    $"multi={bestScore.Signals.MultiUnitOpportunity}, " +
                    $"ambiguity={bestScore.Signals.Ambiguity}, " +
                    $"required={diagnostics.Evidence.RequiredTierPotential}"));
            return best;
        }

        public static RegionConstructionCandidateScore Score(
            int size,
            IReadOnlyList<int> regions,
            IReadOnlyList<RegionFrontierCandidate> frontier,
            RegionConstructionState state,
            RegionFrontierCandidate candidate,
            RegionStrategy strategy,
            DifficultyConstructionRecipe recipe,
            int seed,
            int step)
        {
            var same = CountNeighbors(
                size, regions, candidate.CellIndex, candidate.RegionId);
            var count = state.CurrentRegionSizes[candidate.RegionId];
            var row = candidate.CellIndex / size;
            var column = candidate.CellIndex % size;
            var strategyRaw = strategy switch
            {
                RegionStrategy.Compact => same * 2500 - count * 120,
                RegionStrategy.Balanced => -count * 500 + same * 500,
                RegionStrategy.Directional =>
                    (row + column) * 300 - count * 120,
                RegionStrategy.Mixed => same * 1600 - count * 100,
                _ => 0
            };
            var noise = Math.Abs(DeterministicRandom.DeriveSeed(
                seed, unchecked(step * 397 + candidate.CellIndex * 31 +
                                candidate.RegionId * 17))) % 1001 - 500;
            var geometry = Clamp(strategyRaw + noise);
            var signals = RegionConstructionLogicEvaluator.Evaluate(
                size, regions, frontier, state, candidate);
            return ScoreSignals(
                geometry, signals, recipe, state.LogicFeedbackBias,
                state.SearchFeedback);
        }

        public static RegionConstructionCandidateScore ScoreSignals(
            int geometry,
            RegionConstructionLogicSignals signals,
            DifficultyConstructionRecipe recipe,
            int feedbackBias = 0,
            DifficultyConstructionFeedback feedback = null)
        {
            var evidence = DifficultyConstructionEvidence.FromSignals(
                recipe.Tier, signals);
            var logicRaw =
                signals.ForcedOpportunity * recipe.ForcedMoveWeight +
                signals.LineLockOpportunity * recipe.LineLockWeight +
                signals.MultiUnitOpportunity * recipe.MultiUnitWeight +
                signals.Ambiguity * recipe.AmbiguityWeight +
                signals.StallOpportunity * recipe.StallWeight +
                evidence.RequiredTierPotential *
                (recipe.Tier >= DifficultyRank.R3 ? 80 : 35) -
                (recipe.Tier == DifficultyRank.R3
                    ? evidence.R2EarlyUnlock * 90 +
                      evidence.R1EarlyUnlock * 55
                    : 0) +
                (recipe.Tier == DifficultyRank.R4
                    ? evidence.ContradictionPotential * 90 -
                      evidence.DeadAmbiguity * 100
                    : 0);
            var logic = Clamp(
                logicRaw / DifficultyConstructionRecipe.WeightBasis +
                feedbackBias + (feedback?.ScoreBias(evidence) ?? 0));
            var risk = Clamp(signals.Risk * recipe.RiskWeight /
                             DifficultyConstructionRecipe.WeightBasis);
            var weightedGeometry = Clamp(
                geometry * recipe.GeometryWeight /
                DifficultyConstructionRecipe.WeightBasis);
            return new RegionConstructionCandidateScore(
                weightedGeometry, logic, risk,
                Clamp(weightedGeometry + logic - risk), signals);
        }

        private static int CountNeighbors(
            int size, IReadOnlyList<int> regions, int cell, int region)
        {
            var row = cell / size;
            var column = cell % size;
            var count = 0;
            if (row > 0 && regions[cell - size] == region) count++;
            if (row + 1 < size && regions[cell + size] == region) count++;
            if (column > 0 && regions[cell - 1] == region) count++;
            if (column + 1 < size && regions[cell + 1] == region) count++;
            return count;
        }

        private static int Clamp(int value) => Math.Max(
            -DifficultyConstructionRecipe.ScoreLimit,
            Math.Min(DifficultyConstructionRecipe.ScoreLimit, value));
    }

}
