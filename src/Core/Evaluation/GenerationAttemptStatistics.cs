using System;
using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public sealed class GenerationAttemptSnapshot
    {
        public int AttemptNumber { get; internal set; }
        public int SolutionAttempt { get; internal set; }
        public int RegionAttempt { get; internal set; }
        public int MutationAttempt { get; internal set; }
        public GenerationFailureCode RejectionReason { get; internal set; }
        public HumanSolveStatus? HumanStatus { get; internal set; }
        public DifficultyRank? ActualDifficulty { get; internal set; }
        public string Detail { get; internal set; } = string.Empty;
    }

    public sealed class GenerationAttemptStatistics
    {
        // TotalAttempts is retained as the compatibility name for total
        // candidate evaluations (region candidates + mutation candidates).
        public int TotalAttempts { get; private set; }
        public int CandidateAttemptCount => TotalAttempts;
        public int SolutionAttemptCount { get; private set; }
        public int UniqueSolutionPatternCount { get; private set; }
        public int DuplicateSolutionPatternCount { get; private set; }
        public int RegionAttemptCount { get; private set; }
        public int MutationAttemptCount { get; private set; }
        public int AcceptedCandidateCount { get; private set; }
        public int SolutionSearchExhaustedCount { get; private set; }
        public int RegionSearchExhaustedCount { get; private set; }
        public int MutationSearchExhaustedCount { get; private set; }
        public Dictionary<GenerationFailureCode, int> RejectionCounts { get; } =
            new();
        public Dictionary<HumanSolveStatus, int> HumanSolveStatusCounts { get; } =
            new();
        public Dictionary<DifficultyRank, int> ActualDifficultyCounts { get; } =
            new();
        public int ExactSolverBudgetExceededCount { get; private set; }
        public int HumanSolverBudgetExceededCount { get; private set; }
        public Dictionary<RepairProgress, int> RepairProgressCounts { get; } =
            new();
        public Dictionary<RepairProgress, int> DifficultyRepairProgressCounts { get; } =
            new();
        public Dictionary<SolutionCountCategory, int> SolutionCountCategoryCounts { get; } =
            new();
        public int UniquenessRepairAttemptCount { get; private set; }
        public int RepairRollbackCount { get; private set; }
        public int MultipleToUniqueCount { get; private set; }
        public int ProductiveTargetSolutionCount { get; private set; }
        public int ClosestBoundedSolutionCount { get; private set; } = int.MaxValue;
        public int TargetSolutionsProbed { get; private set; }
        public int TargetSolutionsRejectedEarly { get; private set; }
        public int CandidatesAbandonedEarly { get; private set; }
        public int DifficultyEvaluationCount { get; private set; }
        public int DifficultyRepairAttemptCount { get; private set; }
        public int DifficultyRepairImprovedCount { get; private set; }
        public int DifficultyRepairLostUniqueCount { get; private set; }
        public Dictionary<string, int> DifficultyRepairTransitionCounts { get; } =
            new(StringComparer.Ordinal);
        public int SolverGuidedProposalCount { get; private set; }
        public int SolverGuidedSingleStepCount { get; private set; }
        public int SolverGuidedTwoStepCount { get; private set; }
        public int SolverGuidedTargetedCount { get; private set; }
        public int SolverGuidedBroadFallbackCount { get; private set; }
        public int SolverGuidedCommitCount { get; private set; }
        public int SolverGuidedRollbackCount { get; private set; }
        public int SolverGuidedLostUniqueCount { get; private set; }
        public Dictionary<RegionRepairIntentType, int> RepairIntentCounts { get; } =
            new();
        public Dictionary<SolverGuidedRollbackReason, int>
            SolverGuidedRollbackReasonCounts { get; } = new();
        public Dictionary<string, int> SolverGuidedStateTransitionCounts { get; } =
            new(StringComparer.Ordinal);
        public int PreRepairExactTargetCount { get; private set; }
        public int PreRepairNearTargetCount { get; private set; }
        public int PreRepairTooEasyCount { get; private set; }
        public int PreRepairTooHardCount { get; private set; }
        public int PreRepairStalledCount { get; private set; }
        public int PreRepairNotEvaluableCount { get; private set; }
        public int PreRepairInfrastructureFailureCount { get; private set; }
        public int PreRepairDistanceTotal { get; private set; }
        public int PreRepairDistanceSampleCount { get; private set; }
        public int GuidedAttemptCount { get; private set; }
        public int LegacyFallbackAttemptCount { get; private set; }
        public int GuidedPreRepairExactCount { get; private set; }
        public int LegacyPreRepairExactCount { get; private set; }
        public int RepairEligibleHighCount { get; private set; }
        public int RepairEligibleMediumCount { get; private set; }
        public int RepairEligibleLowCount { get; private set; }
        public int RepairRejectedCount { get; private set; }
        public int R1EarlyUnlockRejectedCount { get; private set; }
        public int R2EarlyUnlockRejectedCount { get; private set; }
        public int R3RequiredOpportunityCount { get; private set; }
        public int R4ControlledAmbiguityCount { get; private set; }
        public int R4DeadAmbiguityCount { get; private set; }
        public int PositiveEvidenceTotal { get; private set; }
        public int NegativeEvidenceTotal { get; private set; }
        public int RequiredTierPotentialTotal { get; private set; }
        public int EvidenceSampleCount { get; private set; }
        public Dictionary<CandidateOutcome, int> CandidateOutcomeCounts {
            get; } = new();
        public Dictionary<DifficultyRank, int>
            RequiredPotentialByActualTotal { get; } = new();
        public Dictionary<DifficultyRank, int>
            EvidenceSamplesByActual { get; } = new();
        public float AveragePreRepairTargetDistance =>
            PreRepairDistanceSampleCount == 0
                ? 0f
                : PreRepairDistanceTotal /
                  (float)PreRepairDistanceSampleCount;
        public float AverageRepairsPerAcceptedLevel =>
            AcceptedCandidateCount == 0
                ? 0f
                : DifficultyRepairAttemptCount /
                  (float)AcceptedCandidateCount;
        public GenerationAttemptSnapshot LastAttempt { get; private set; } =
            new();

        public void Record(
            GenerationFailureCode reason,
            HumanSolveResult human = null,
            string detail = null,
            int solutionAttempt = 0,
            int regionAttempt = 0,
            int mutationAttempt = 0)
        {
            TotalAttempts++;
            Increment(RejectionCounts, reason);
            if (human != null)
            {
                Increment(HumanSolveStatusCounts, human.Status);
                if (human.Status == HumanSolveStatus.Solved)
                    Increment(
                        ActualDifficultyCounts,
                        human.ActualDifficulty);
                if (human.Status ==
                        HumanSolveStatus.HumanNodeBudgetExceeded ||
                    human.Status ==
                        HumanSolveStatus.ContradictionBudgetExceeded)
                    HumanSolverBudgetExceededCount++;
            }
            if (reason == GenerationFailureCode.ExactSolverBudgetExceeded)
                ExactSolverBudgetExceededCount++;
            LastAttempt = new GenerationAttemptSnapshot
            {
                AttemptNumber = TotalAttempts,
                SolutionAttempt = solutionAttempt,
                RegionAttempt = regionAttempt,
                MutationAttempt = mutationAttempt,
                RejectionReason = reason,
                HumanStatus = human?.Status,
                ActualDifficulty = human?.Status == HumanSolveStatus.Solved
                    ? human.ActualDifficulty
                    : null,
                Detail = detail ?? human?.FailureDetail ?? string.Empty
            };
        }

        public void RecordSolutionAttempt(bool uniquePattern)
        {
            SolutionAttemptCount++;
            if (uniquePattern) UniqueSolutionPatternCount++;
            else DuplicateSolutionPatternCount++;
        }

        public void RecordSolutionGenerationAttempt() =>
            SolutionAttemptCount++;

        public void RecordRegionAttempt() => RegionAttemptCount++;
        public void RecordMutationAttempt() => MutationAttemptCount++;

        public void RecordRepairProgress(RepairProgress progress) =>
            RecordRepair(progress);

        public void RecordExactCount(SolutionCountResult result)
        {
            var category = Classify(result);
            Increment(SolutionCountCategoryCounts, category);
            if (result != null &&
                (result.Status == SolutionCountStatus.Unique ||
                 result.Status == SolutionCountStatus.Multiple))
                ClosestBoundedSolutionCount = System.Math.Min(
                    ClosestBoundedSolutionCount,
                    result.SolutionCount);
        }

        public void RecordProductiveTargetSolution() =>
            ProductiveTargetSolutionCount++;

        public void RecordTargetSolutionProbed() => TargetSolutionsProbed++;

        public void RecordTargetSolutionRejectedEarly(int abandonedCandidates)
        {
            TargetSolutionsRejectedEarly++;
            CandidatesAbandonedEarly += System.Math.Max(0, abandonedCandidates);
        }

        public void RecordDifficultyEvaluation() => DifficultyEvaluationCount++;

        public void RecordDifficultyRepair(
            RepairProgress progress,
            HumanSolveResult before = null,
            HumanSolveResult after = null,
            SolutionCountResult exactAfter = null)
        {
            DifficultyRepairAttemptCount++;
            Increment(DifficultyRepairProgressCounts, progress);
            if (progress == RepairProgress.Improved ||
                progress == RepairProgress.UniqueReached)
                DifficultyRepairImprovedCount++;
            if (exactAfter?.Status == SolutionCountStatus.Multiple)
                DifficultyRepairLostUniqueCount++;
            if (before?.Status == HumanSolveStatus.Solved &&
                after?.Status == HumanSolveStatus.Solved)
                Increment(
                    DifficultyRepairTransitionCounts,
                    $"{before.ActualDifficulty}->{after.ActualDifficulty}");
        }

        public void RecordSolverGuidedProposal(SolverGuidedRepairPlan plan)
        {
            if (plan == null) return;
            SolverGuidedProposalCount++;
            Increment(RepairIntentCounts, plan.Intent.Type);
            if (plan.Moves.Count == 1) SolverGuidedSingleStepCount++;
            else if (plan.Moves.Count == 2) SolverGuidedTwoStepCount++;
            if (plan.UsedBroadFallback) SolverGuidedBroadFallbackCount++;
            else SolverGuidedTargetedCount++;
        }

        public void RecordSolverGuidedOutcome(SolverGuidedRepairOutcome outcome)
        {
            if (outcome == null) return;
            if (outcome.Decision == SolverGuidedRepairDecision.Committed)
                SolverGuidedCommitCount++;
            else if (outcome.Decision == SolverGuidedRepairDecision.RolledBack)
            {
                SolverGuidedRollbackCount++;
                Increment(
                    SolverGuidedRollbackReasonCounts,
                    outcome.RollbackReason);
                if (outcome.RollbackReason ==
                    SolverGuidedRollbackReason.LostUnique)
                    SolverGuidedLostUniqueCount++;
            }
            Increment(
                SolverGuidedStateTransitionCounts,
                $"{outcome.Before}->{outcome.After}");
        }

        public void RecordPreRepair(ConstructionTargetDistance distance)
        {
            switch (distance.Classification)
            {
                case ConstructionTargetClassification.ExactTarget:
                    PreRepairExactTargetCount++;
                    break;
                case ConstructionTargetClassification.NearTarget:
                    PreRepairNearTargetCount++;
                    break;
                case ConstructionTargetClassification.TooEasy:
                    PreRepairTooEasyCount++;
                    break;
                case ConstructionTargetClassification.TooHard:
                    PreRepairTooHardCount++;
                    break;
                case ConstructionTargetClassification.Stalled:
                    PreRepairStalledCount++;
                    break;
                case ConstructionTargetClassification.NotEvaluable:
                    PreRepairNotEvaluableCount++;
                    break;
                default:
                    PreRepairInfrastructureFailureCount++;
                    break;
            }
            if (distance.Distance >= 0)
            {
                PreRepairDistanceTotal += distance.Distance;
                PreRepairDistanceSampleCount++;
            }
        }

        public void RecordProductionCandidate(
            RegionConstructionDiagnostics construction,
            CandidateOutcome outcome,
            RepairEligibility eligibility,
            DifficultyRank? actual = null)
        {
            Increment(CandidateOutcomeCounts, outcome);
            if (construction?.Mode == RegionConstructionMode.DifficultyGuided)
            {
                GuidedAttemptCount++;
                if (outcome == CandidateOutcome.ExactTarget)
                    GuidedPreRepairExactCount++;
            }
            else if (construction?.Mode == RegionConstructionMode.Legacy)
            {
                if (construction.LegacyFallbackUsed)
                    LegacyFallbackAttemptCount++;
                if (outcome == CandidateOutcome.ExactTarget)
                    LegacyPreRepairExactCount++;
            }
            switch (eligibility)
            {
                case RepairEligibility.HighPotential:
                    RepairEligibleHighCount++;
                    break;
                case RepairEligibility.MediumPotential:
                    RepairEligibleMediumCount++;
                    break;
                case RepairEligibility.LowPotential:
                    RepairEligibleLowCount++;
                    RepairRejectedCount++;
                    break;
                default:
                    RepairRejectedCount++;
                    break;
            }
            var evidence = construction?.Evidence ?? default;
            if (construction != null)
            {
                PositiveEvidenceTotal += evidence.PositiveEvidence;
                NegativeEvidenceTotal += evidence.NegativeEvidence;
                RequiredTierPotentialTotal += evidence.RequiredTierPotential;
                EvidenceSampleCount++;
                if (actual.HasValue)
                {
                    Add(
                        RequiredPotentialByActualTotal,
                        actual.Value,
                        evidence.RequiredTierPotential);
                    Increment(EvidenceSamplesByActual, actual.Value);
                }
            }
            if (eligibility <= RepairEligibility.LowPotential &&
                evidence.DominantNegative ==
                ConstructionEvidenceType.EarlyR1Unlock)
                R1EarlyUnlockRejectedCount++;
            if (eligibility <= RepairEligibility.LowPotential &&
                evidence.DominantNegative ==
                ConstructionEvidenceType.EarlyR2Unlock)
                R2EarlyUnlockRejectedCount++;
            if (evidence.DominantPositive ==
                ConstructionEvidenceType.MultiUnit)
                R3RequiredOpportunityCount++;
            if (evidence.ControlledAmbiguity > evidence.DeadAmbiguity)
                R4ControlledAmbiguityCount++;
            else if (evidence.DeadAmbiguity > 0)
                R4DeadAmbiguityCount++;
        }

        private void RecordRepair(RepairProgress progress)
        {
            UniquenessRepairAttemptCount++;
            Increment(RepairProgressCounts, progress);
            if (progress == RepairProgress.Neutral ||
                progress == RepairProgress.Worse ||
                progress == RepairProgress.Invalid)
                RepairRollbackCount++;
            if (progress == RepairProgress.UniqueReached)
                MultipleToUniqueCount++;
        }

        public void RecordAccepted(
            HumanSolveResult human,
            int solutionAttempt,
            int regionAttempt,
            int mutationAttempt)
        {
            TotalAttempts++;
            AcceptedCandidateCount++;
            if (human != null)
            {
                Increment(HumanSolveStatusCounts, human.Status);
                if (human.Status == HumanSolveStatus.Solved)
                    Increment(ActualDifficultyCounts, human.ActualDifficulty);
            }
            LastAttempt = new GenerationAttemptSnapshot
            {
                AttemptNumber = TotalAttempts,
                SolutionAttempt = solutionAttempt,
                RegionAttempt = regionAttempt,
                MutationAttempt = mutationAttempt,
                RejectionReason = GenerationFailureCode.None,
                HumanStatus = human?.Status,
                ActualDifficulty = human?.Status == HumanSolveStatus.Solved
                    ? human.ActualDifficulty
                    : null
            };
        }

        public void RecordSolutionSearchExhausted() =>
            SolutionSearchExhaustedCount++;

        public void RecordRegionSearchExhausted() =>
            RegionSearchExhaustedCount++;

        public void RecordMutationSearchExhausted() =>
            MutationSearchExhaustedCount++;

        public void RecordSearchFailure(
            GenerationFailureCode reason,
            string detail = null,
            int solutionAttempt = 0,
            int regionAttempt = 0,
            int mutationAttempt = 0)
        {
            Increment(RejectionCounts, reason);
            LastAttempt = new GenerationAttemptSnapshot
            {
                AttemptNumber = TotalAttempts,
                SolutionAttempt = solutionAttempt,
                RegionAttempt = regionAttempt,
                MutationAttempt = mutationAttempt,
                RejectionReason = reason,
                Detail = detail ?? string.Empty
            };
        }

        public void Merge(GenerationAttemptStatistics other)
        {
            if (other == null) return;
            TotalAttempts += other.TotalAttempts;
            SolutionAttemptCount += other.SolutionAttemptCount;
            UniqueSolutionPatternCount += other.UniqueSolutionPatternCount;
            DuplicateSolutionPatternCount += other.DuplicateSolutionPatternCount;
            RegionAttemptCount += other.RegionAttemptCount;
            MutationAttemptCount += other.MutationAttemptCount;
            AcceptedCandidateCount += other.AcceptedCandidateCount;
            SolutionSearchExhaustedCount += other.SolutionSearchExhaustedCount;
            RegionSearchExhaustedCount += other.RegionSearchExhaustedCount;
            MutationSearchExhaustedCount += other.MutationSearchExhaustedCount;
            MergeCounts(RejectionCounts, other.RejectionCounts);
            MergeCounts(
                HumanSolveStatusCounts,
                other.HumanSolveStatusCounts);
            MergeCounts(
                ActualDifficultyCounts,
                other.ActualDifficultyCounts);
            MergeCounts(RepairProgressCounts, other.RepairProgressCounts);
            MergeCounts(
                DifficultyRepairProgressCounts,
                other.DifficultyRepairProgressCounts);
            MergeCounts(
                SolutionCountCategoryCounts,
                other.SolutionCountCategoryCounts);
            UniquenessRepairAttemptCount += other.UniquenessRepairAttemptCount;
            RepairRollbackCount += other.RepairRollbackCount;
            MultipleToUniqueCount += other.MultipleToUniqueCount;
            ProductiveTargetSolutionCount += other.ProductiveTargetSolutionCount;
            ClosestBoundedSolutionCount = System.Math.Min(
                ClosestBoundedSolutionCount,
                other.ClosestBoundedSolutionCount);
            TargetSolutionsProbed += other.TargetSolutionsProbed;
            TargetSolutionsRejectedEarly +=
                other.TargetSolutionsRejectedEarly;
            CandidatesAbandonedEarly += other.CandidatesAbandonedEarly;
            DifficultyEvaluationCount += other.DifficultyEvaluationCount;
            DifficultyRepairAttemptCount +=
                other.DifficultyRepairAttemptCount;
            DifficultyRepairImprovedCount +=
                other.DifficultyRepairImprovedCount;
            DifficultyRepairLostUniqueCount +=
                other.DifficultyRepairLostUniqueCount;
            MergeCounts(
                DifficultyRepairTransitionCounts,
                other.DifficultyRepairTransitionCounts);
            SolverGuidedProposalCount += other.SolverGuidedProposalCount;
            SolverGuidedSingleStepCount += other.SolverGuidedSingleStepCount;
            SolverGuidedTwoStepCount += other.SolverGuidedTwoStepCount;
            SolverGuidedTargetedCount += other.SolverGuidedTargetedCount;
            SolverGuidedBroadFallbackCount +=
                other.SolverGuidedBroadFallbackCount;
            SolverGuidedCommitCount += other.SolverGuidedCommitCount;
            SolverGuidedRollbackCount += other.SolverGuidedRollbackCount;
            SolverGuidedLostUniqueCount += other.SolverGuidedLostUniqueCount;
            MergeCounts(RepairIntentCounts, other.RepairIntentCounts);
            MergeCounts(
                SolverGuidedRollbackReasonCounts,
                other.SolverGuidedRollbackReasonCounts);
            MergeCounts(
                SolverGuidedStateTransitionCounts,
                other.SolverGuidedStateTransitionCounts);
            PreRepairExactTargetCount += other.PreRepairExactTargetCount;
            PreRepairNearTargetCount += other.PreRepairNearTargetCount;
            PreRepairTooEasyCount += other.PreRepairTooEasyCount;
            PreRepairTooHardCount += other.PreRepairTooHardCount;
            PreRepairStalledCount += other.PreRepairStalledCount;
            PreRepairNotEvaluableCount += other.PreRepairNotEvaluableCount;
            PreRepairInfrastructureFailureCount +=
                other.PreRepairInfrastructureFailureCount;
            PreRepairDistanceTotal += other.PreRepairDistanceTotal;
            PreRepairDistanceSampleCount +=
                other.PreRepairDistanceSampleCount;
            GuidedAttemptCount += other.GuidedAttemptCount;
            LegacyFallbackAttemptCount += other.LegacyFallbackAttemptCount;
            GuidedPreRepairExactCount += other.GuidedPreRepairExactCount;
            LegacyPreRepairExactCount += other.LegacyPreRepairExactCount;
            RepairEligibleHighCount += other.RepairEligibleHighCount;
            RepairEligibleMediumCount += other.RepairEligibleMediumCount;
            RepairEligibleLowCount += other.RepairEligibleLowCount;
            RepairRejectedCount += other.RepairRejectedCount;
            R1EarlyUnlockRejectedCount +=
                other.R1EarlyUnlockRejectedCount;
            R2EarlyUnlockRejectedCount +=
                other.R2EarlyUnlockRejectedCount;
            R3RequiredOpportunityCount +=
                other.R3RequiredOpportunityCount;
            R4ControlledAmbiguityCount +=
                other.R4ControlledAmbiguityCount;
            R4DeadAmbiguityCount += other.R4DeadAmbiguityCount;
            PositiveEvidenceTotal += other.PositiveEvidenceTotal;
            NegativeEvidenceTotal += other.NegativeEvidenceTotal;
            RequiredTierPotentialTotal += other.RequiredTierPotentialTotal;
            EvidenceSampleCount += other.EvidenceSampleCount;
            MergeCounts(CandidateOutcomeCounts, other.CandidateOutcomeCounts);
            MergeCounts(
                RequiredPotentialByActualTotal,
                other.RequiredPotentialByActualTotal);
            MergeCounts(
                EvidenceSamplesByActual,
                other.EvidenceSamplesByActual);
            ExactSolverBudgetExceededCount +=
                other.ExactSolverBudgetExceededCount;
            HumanSolverBudgetExceededCount +=
                other.HumanSolverBudgetExceededCount;
            if (other.TotalAttempts > 0)
                LastAttempt = other.LastAttempt;
        }

        private static void Increment<TKey>(
            IDictionary<TKey, int> counts,
            TKey key) =>
            counts[key] = counts.TryGetValue(key, out var value)
                ? value + 1
                : 1;

        private static void Add<TKey>(
            IDictionary<TKey, int> values,
            TKey key,
            int amount) =>
            values[key] = values.TryGetValue(key, out var current)
                ? current + amount
                : amount;

        private static void MergeCounts<TKey>(
            IDictionary<TKey, int> target,
            IReadOnlyDictionary<TKey, int> source)
        {
            foreach (var item in source)
                target[item.Key] =
                    target.TryGetValue(item.Key, out var value)
                        ? value + item.Value
                        : item.Value;
        }

        private static SolutionCountCategory Classify(
            SolutionCountResult result)
        {
            if (result == null) return SolutionCountCategory.Unknown;
            if (result.Status == SolutionCountStatus.LimitReached)
                return SolutionCountCategory.SolverBudgetExceeded;
            if (result.Status == SolutionCountStatus.Unique)
                return SolutionCountCategory.Unique;
            if (result.Status != SolutionCountStatus.Multiple)
                return SolutionCountCategory.Unknown;
            if (result.SolutionCount == 2) return SolutionCountCategory.Two;
            if (result.SolutionCount <= 5)
                return SolutionCountCategory.ThreeToFive;
            if (result.SolutionCount <= 10)
                return SolutionCountCategory.SixToTen;
            return SolutionCountCategory.ElevenOrMore;
        }
    }
}
