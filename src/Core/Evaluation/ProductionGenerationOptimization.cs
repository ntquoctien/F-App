using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum RegionGenerationAlgorithmVersion
    {
        Legacy = 1,
        DifficultyGuidedV1 = 2,
        DifficultyGuidedV2 = 3
    }

    public enum ProductionGenerationPolicyMode
    {
        LegacyOnly,
        GuidedOnly,
        CurrentHybrid,
        TemplateOnly,
        FinalProductionPolicy
    }

    public enum LegacyValueClassification
    {
        Harmful,
        Neutral,
        Beneficial
    }

    public enum RepairEligibility
    {
        Reject,
        LowPotential,
        MediumPotential,
        HighPotential
    }

    public enum CandidateOutcome
    {
        ExactTarget,
        NearTarget,
        TooEasy,
        TooHard,
        StalledUseful,
        StalledDead,
        Multiple,
        StructuralInvalid,
        QualityFail,
        Duplicate,
        SolverBudgetExceeded,
        InfrastructureFailure
    }

    public enum ConstructionEvidenceType
    {
        None,
        ForcedMove,
        LineLock,
        MultiUnit,
        ControlledAmbiguity,
        ContradictionPotential,
        EarlyR1Unlock,
        EarlyR2Unlock,
        DeadAmbiguity
    }

    public readonly struct DifficultyConstructionEvidence
    {
        public int PositiveEvidence { get; }
        public int NegativeEvidence { get; }
        public int RequiredTierPotential { get; }
        public int R1EarlyUnlock { get; }
        public int R2EarlyUnlock { get; }
        public int ContradictionPotential { get; }
        public int ControlledAmbiguity { get; }
        public int DeadAmbiguity { get; }
        public ConstructionEvidenceType DominantPositive { get; }
        public ConstructionEvidenceType DominantNegative { get; }

        public DifficultyConstructionEvidence(
            int positive,
            int negative,
            int requiredTierPotential,
            int r1EarlyUnlock,
            int r2EarlyUnlock,
            int contradictionPotential,
            int controlledAmbiguity,
            int deadAmbiguity,
            ConstructionEvidenceType dominantPositive,
            ConstructionEvidenceType dominantNegative)
        {
            PositiveEvidence = Clamp(positive);
            NegativeEvidence = Clamp(negative);
            RequiredTierPotential = ClampSigned(requiredTierPotential);
            R1EarlyUnlock = Clamp(r1EarlyUnlock);
            R2EarlyUnlock = Clamp(r2EarlyUnlock);
            ContradictionPotential = Clamp(contradictionPotential);
            ControlledAmbiguity = Clamp(controlledAmbiguity);
            DeadAmbiguity = Clamp(deadAmbiguity);
            DominantPositive = dominantPositive;
            DominantNegative = dominantNegative;
        }

        public static DifficultyConstructionEvidence FromSignals(
            DifficultyRank target,
            RegionConstructionLogicSignals signals)
        {
            var r1 = signals.ForcedOpportunity;
            var r2 = signals.LineLockOpportunity;
            var contradiction = signals.ContradictionPotential;
            var controlled = Math.Min(
                signals.Ambiguity,
                (signals.StallOpportunity + contradiction) / 2);
            var dead = Math.Max(0, signals.Ambiguity - controlled);
            int positive;
            int negative;
            ConstructionEvidenceType positiveType;
            ConstructionEvidenceType negativeType;
            switch (target)
            {
                case DifficultyRank.R1:
                    positive = r1;
                    negative = (r2 + signals.MultiUnitOpportunity + dead) / 3;
                    positiveType = ConstructionEvidenceType.ForcedMove;
                    negativeType = signals.MultiUnitOpportunity >= r2
                        ? ConstructionEvidenceType.MultiUnit
                        : ConstructionEvidenceType.LineLock;
                    break;
                case DifficultyRank.R2:
                    positive = r2;
                    negative = (r1 + signals.MultiUnitOpportunity) / 2;
                    positiveType = ConstructionEvidenceType.LineLock;
                    negativeType = r1 >= signals.MultiUnitOpportunity
                        ? ConstructionEvidenceType.EarlyR1Unlock
                        : ConstructionEvidenceType.MultiUnit;
                    break;
                case DifficultyRank.R3:
                    positive = signals.MultiUnitOpportunity;
                    negative = (r1 * 3 + r2 * 4) / 7;
                    positiveType = ConstructionEvidenceType.MultiUnit;
                    negativeType = r2 >= r1
                        ? ConstructionEvidenceType.EarlyR2Unlock
                        : ConstructionEvidenceType.EarlyR1Unlock;
                    break;
                case DifficultyRank.R4:
                    positive = (controlled + contradiction) / 2;
                    negative = Math.Max(dead, Math.Max(r1, r2));
                    positiveType = contradiction >= controlled
                        ? ConstructionEvidenceType.ContradictionPotential
                        : ConstructionEvidenceType.ControlledAmbiguity;
                    negativeType = dead >= Math.Max(r1, r2)
                        ? ConstructionEvidenceType.DeadAmbiguity
                        : r2 >= r1
                            ? ConstructionEvidenceType.EarlyR2Unlock
                            : ConstructionEvidenceType.EarlyR1Unlock;
                    break;
                default:
                    positive = 0;
                    negative = 0;
                    positiveType = ConstructionEvidenceType.None;
                    negativeType = ConstructionEvidenceType.None;
                    break;
            }
            return new DifficultyConstructionEvidence(
                positive,
                negative,
                positive - negative,
                r1,
                r2,
                contradiction,
                controlled,
                dead,
                positiveType,
                negativeType);
        }

        private static int Clamp(int value) => Math.Max(
            0, Math.Min(DifficultyConstructionRecipe.ScoreLimit, value));
        private static int ClampSigned(int value) => Math.Max(
            -DifficultyConstructionRecipe.ScoreLimit,
            Math.Min(DifficultyConstructionRecipe.ScoreLimit, value));
    }

    public sealed class DifficultyConstructionFeedback
    {
        private readonly int[] failedActualTierCounts = new int[6];
        public DifficultyRank TargetDifficulty { get; }
        public int R1EarlyUnlockCount { get; private set; }
        public int R2EarlyUnlockCount { get; private set; }
        public int R3OpportunityMissCount { get; private set; }
        public int StalledCount { get; private set; }
        public int DeadAmbiguityCount { get; private set; }
        public int ObservationCount { get; private set; }
        public int SolutionObservationCount { get; private set; }

        public DifficultyConstructionFeedback(DifficultyRank target) =>
            TargetDifficulty = target;

        public void BeginSolution() => SolutionObservationCount = 0;

        public void Observe(
            GenerationCandidateEvaluation evaluation,
            RegionLogicAnalysis analysis,
            CandidateOutcome outcome)
        {
            ObservationCount++;
            SolutionObservationCount++;
            if (evaluation?.HumanSolve?.Status == HumanSolveStatus.Solved)
            {
                var actual = evaluation.HumanSolve.ActualDifficulty;
                if (actual != TargetDifficulty)
                    failedActualTierCounts[(int)actual]++;
                if (actual == DifficultyRank.R1 &&
                    TargetDifficulty >= DifficultyRank.R2)
                    R1EarlyUnlockCount++;
                if (actual == DifficultyRank.R2 &&
                    TargetDifficulty >= DifficultyRank.R3)
                    R2EarlyUnlockCount++;
                if (TargetDifficulty == DifficultyRank.R3 &&
                    actual < DifficultyRank.R3)
                    R3OpportunityMissCount++;
            }
            if (outcome == CandidateOutcome.StalledUseful ||
                outcome == CandidateOutcome.StalledDead)
                StalledCount++;
            if (outcome == CandidateOutcome.StalledDead ||
                analysis?.FirstStall != null &&
                analysis.R4Evidence.Count == 0)
                DeadAmbiguityCount++;
        }

        public int ScoreBias(DifficultyConstructionEvidence evidence)
        {
            var pressure = Math.Min(8, SolutionObservationCount);
            if (TargetDifficulty == DifficultyRank.R3)
                return Clamp(
                    evidence.RequiredTierPotential * pressure / 16 -
                    evidence.R2EarlyUnlock *
                    Math.Min(8, R2EarlyUnlockCount) / 12 -
                    evidence.R1EarlyUnlock *
                    Math.Min(8, R1EarlyUnlockCount) / 16);
            if (TargetDifficulty == DifficultyRank.R4)
                return Clamp(
                    evidence.ControlledAmbiguity * pressure / 20 +
                    evidence.ContradictionPotential * pressure / 16 -
                    evidence.DeadAmbiguity *
                    Math.Min(8, DeadAmbiguityCount) / 12);
            return Clamp(
                evidence.RequiredTierPotential * pressure / 24);
        }

        public int FailedAt(DifficultyRank tier) =>
            failedActualTierCounts[(int)tier];

        private static int Clamp(int value) => Math.Max(
            -DifficultyConstructionRecipe.ScoreLimit,
            Math.Min(DifficultyConstructionRecipe.ScoreLimit, value));
    }

    public static class CandidateOutcomeClassifier
    {
        public static CandidateOutcome Classify(
            GenerationCandidateEvaluation value,
            GenerationRequest request,
            RegionLogicAnalysis analysis = null)
        {
            if (value == null || request == null)
                return CandidateOutcome.InfrastructureFailure;
            if (value.Failure == GenerationFailureCode.StructuralInvalid)
                return CandidateOutcome.StructuralInvalid;
            if (value.Failure == GenerationFailureCode.QualityBelowMinimum ||
                value.Failure == GenerationFailureCode.RegionShapeBelowMinimum)
                return CandidateOutcome.QualityFail;
            if (value.Failure == GenerationFailureCode.Duplicate ||
                value.Failure == GenerationFailureCode.ExactDuplicate)
                return CandidateOutcome.Duplicate;
            if (value.Failure == GenerationFailureCode.ExactSolverBudgetExceeded ||
                value.Failure == GenerationFailureCode.HumanNodeBudgetExceeded ||
                value.Failure == GenerationFailureCode.ContradictionBudgetExceeded)
                return CandidateOutcome.SolverBudgetExceeded;
            if (value.ExactCount?.Status == SolutionCountStatus.Multiple)
                return CandidateOutcome.Multiple;
            var solve = value.HumanSolve;
            if (solve == null)
                return CandidateOutcome.InfrastructureFailure;
            if (solve.Status != HumanSolveStatus.Solved)
            {
                var useful = analysis != null &&
                             (analysis.R3Evidence.Count > 0 ||
                              analysis.R4Evidence.Count > 0 ||
                              analysis.FirstStall != null &&
                              analysis.CriticalCells.Count > 0);
                return useful
                    ? CandidateOutcome.StalledUseful
                    : CandidateOutcome.StalledDead;
            }
            if (solve.ActualDifficulty == request.TargetDifficulty)
                return CandidateOutcome.ExactTarget;
            var delta = (int)solve.ActualDifficulty -
                        (int)request.TargetDifficulty;
            if (Math.Abs(delta) == 1) return CandidateOutcome.NearTarget;
            return delta < 0
                ? CandidateOutcome.TooEasy
                : CandidateOutcome.TooHard;
        }
    }

    public static class RepairEligibilityEvaluator
    {
        public static RepairEligibility Evaluate(
            GenerationCandidateEvaluation value,
            GenerationRequest request,
            RegionConstructionDiagnostics construction,
            RegionLogicAnalysis analysis)
        {
            if (value?.ExactCount?.Status != SolutionCountStatus.Unique ||
                value.HumanSolve == null || request == null)
                return RepairEligibility.Reject;
            if (value.HumanSolve.Status != HumanSolveStatus.Solved)
            {
                if (request.TargetDifficulty == DifficultyRank.R4 &&
                    construction?.Evidence.ContradictionPotential >= 250)
                    return RepairEligibility.HighPotential;
                return analysis?.FirstStall != null
                    ? RepairEligibility.MediumPotential
                    : RepairEligibility.Reject;
            }
            var delta = (int)request.TargetDifficulty -
                        (int)value.HumanSolve.ActualDifficulty;
            if (delta == 0) return RepairEligibility.Reject;
            var required = construction?.Evidence.RequiredTierPotential ?? 0;
            if (Math.Abs(delta) == 1)
                return RepairEligibility.HighPotential;
            if (delta > 1 && required > 250)
                return RepairEligibility.LowPotential;
            return RepairEligibility.Reject;
        }

        public static int ResolveRepairLimit(
            RepairEligibility eligibility,
            int configuredMaximum) => eligibility switch
            {
                RepairEligibility.HighPotential => configuredMaximum,
                RepairEligibility.MediumPotential => Math.Min(
                    configuredMaximum, Math.Max(1, configuredMaximum / 2)),
                _ => 0
            };
    }

    public static class ProductionGenerationPolicy
    {
        public const RegionGenerationAlgorithmVersion AlgorithmVersion =
            RegionGenerationAlgorithmVersion.DifficultyGuidedV2;

        public static LegacyValueClassification LegacyValue(
            int boardSize,
            DifficultyRank tier)
        {
            if (boardSize < 7 || boardSize > 12)
                return LegacyValueClassification.Neutral;
            if (tier == DifficultyRank.R1)
                return LegacyValueClassification.Beneficial;
            if (tier == DifficultyRank.R2)
                return LegacyValueClassification.Harmful;
            if (tier == DifficultyRank.R3)
                return boardSize >= 9
                    ? LegacyValueClassification.Harmful
                    : LegacyValueClassification.Neutral;
            if (tier == DifficultyRank.R4)
                return boardSize <= 8
                    ? LegacyValueClassification.Beneficial
                    : LegacyValueClassification.Harmful;
            return LegacyValueClassification.Neutral;
        }

        public static bool TemplateIsBeneficial(
            int boardSize,
            DifficultyRank tier) =>
            tier == DifficultyRank.R4 && boardSize >= 9 ||
            tier == DifficultyRank.R3 && boardSize >= 9 && boardSize <= 12;

        public static RegionConstructionMode ResolveMode(
            ProductionGenerationPolicyMode mode,
            int boardSize,
            DifficultyRank tier,
            int solutionAttempt,
            DifficultyConstructionFeedback feedback,
            out bool legacyFallbackUsed)
        {
            legacyFallbackUsed = false;
            switch (mode)
            {
                case ProductionGenerationPolicyMode.LegacyOnly:
                    return RegionConstructionMode.Legacy;
                case ProductionGenerationPolicyMode.GuidedOnly:
                case ProductionGenerationPolicyMode.TemplateOnly:
                    return RegionConstructionMode.DifficultyGuided;
                case ProductionGenerationPolicyMode.CurrentHybrid:
                    legacyFallbackUsed = (solutionAttempt & 1) == 1;
                    return legacyFallbackUsed
                        ? RegionConstructionMode.Legacy
                        : RegionConstructionMode.DifficultyGuided;
                default:
                    var beneficial = LegacyValue(boardSize, tier) ==
                                     LegacyValueClassification.Beneficial;
                    var guidedEvidenceExhausted = solutionAttempt >= 1 &&
                        (feedback?.ObservationCount ?? 0) >= 1;
                    legacyFallbackUsed = beneficial && guidedEvidenceExhausted;
                    return legacyFallbackUsed
                        ? RegionConstructionMode.Legacy
                        : RegionConstructionMode.DifficultyGuided;
            }
        }
    }
}
