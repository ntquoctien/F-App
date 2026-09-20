using System;
using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public sealed class LogicFirstGenerationSearch
    {
        private readonly int size;
        private readonly DifficultyRank target;
        private readonly int seed;
        private readonly LogicFirstSearchBudget searchBudget;
        private readonly GenerationSolverBudgets solverBudgets;
        private readonly float minimumQuality;
        private readonly float minimumShape;
        private readonly ISet<string> signatures;
        private readonly int levelIndex;
        private readonly LogicBlueprintFamilyUsageState familyUsage;
        private CertifiedLogicBlueprintFixture fixture;
        private LogicFirstCandidateValidation validation;
        private LogicFirstCandidateValidation lastValidation;
        private int blueprintOrdinal;
        private string previousFamilyId = string.Empty;
        private bool cancelled;

        public LogicFirstSearchProgress Progress { get; } = new();
        public LogicFirstAttemptStatistics Statistics { get; } = new();
        public LogicFirstGenerationResult Result { get; private set; }
        public bool IsFinished => Result != null;

        public LogicFirstGenerationSearch(
            int boardSize,
            DifficultyRank targetTier,
            int baseSeed,
            LogicFirstSearchBudget hierarchyBudget,
            GenerationSolverBudgets validationBudgets,
            float minimumQualityScore = 0f,
            float minimumRegionShapeScore = 0f,
            ISet<string> existingSignatures = null,
            int generatedLevelIndex = 0,
            LogicBlueprintFamilyUsageState familyUsageState = null)
        {
            size = boardSize;
            target = targetTier;
            seed = baseSeed;
            searchBudget = hierarchyBudget;
            solverBudgets = validationBudgets;
            minimumQuality = minimumQualityScore;
            minimumShape = minimumRegionShapeScore;
            signatures = existingSignatures;
            levelIndex = generatedLevelIndex;
            familyUsage = familyUsageState ??
                          new LogicBlueprintFamilyUsageState();
            Progress.Stage = IsValid()
                ? LogicFirstSearchStage.Blueprint
                : LogicFirstSearchStage.Invalid;
            if (!IsValid()) Finish(false,
                LogicFirstFailureCode.InvalidRequest,
                "Board, target, or budget is invalid.");
        }

        public void Step(int operationCap = 1)
        {
            if (IsFinished || Progress.IsPaused || operationCap <= 0) return;
            for (var operation = 0;
                 operation < operationCap && !IsFinished &&
                 !Progress.IsPaused; operation++)
            {
                if (cancelled)
                {
                    Progress.Stage = LogicFirstSearchStage.Cancelled;
                    Finish(false, LogicFirstFailureCode.Cancelled,
                        "Generation cancelled.");
                    return;
                }
                if (Progress.Operations >= searchBudget.MaximumOperations)
                {
                    Progress.Stage = LogicFirstSearchStage.Exhausted;
                    Finish(false, LogicFirstFailureCode.SearchBudgetExhausted,
                        "Deterministic operation budget exhausted.");
                    return;
                }
                Progress.Operations++;
                ExecuteStage();
            }
        }

        public void Pause()
        {
            if (!IsFinished) Progress.IsPaused = true;
        }

        public void Resume()
        {
            if (!IsFinished) Progress.IsPaused = false;
        }

        public void Cancel()
        {
            if (!IsFinished) cancelled = true;
        }

        private void ExecuteStage()
        {
            switch (Progress.Stage)
            {
                case LogicFirstSearchStage.Blueprint:
                    BuildBlueprint();
                    break;
                case LogicFirstSearchStage.CatPlacement:
                    Statistics.CatPlacementAttempts++;
                    Progress.CatPlacementAttempt = 1;
                    Progress.Stage = LogicFirstSearchStage.LogicCore;
                    break;
                case LogicFirstSearchStage.LogicCore:
                    Statistics.LogicCoreAttempts++;
                    Progress.LogicCoreAttempt = 1;
                    Progress.Stage = LogicFirstSearchStage.RegionCompletion;
                    break;
                case LogicFirstSearchStage.RegionCompletion:
                    Statistics.RegionCompletionAttempts++;
                    Progress.RegionCompletionAttempt = 1;
                    Progress.Stage = LogicFirstSearchStage.StructuralValidation;
                    break;
                case LogicFirstSearchStage.StructuralValidation:
                    ValidateCandidate();
                    break;
                case LogicFirstSearchStage.Repair:
                    RepairCandidate();
                    break;
                default:
                    Finish(false, LogicFirstFailureCode.InfrastructureFailure,
                        "Unexpected LogicFirst search stage.");
                    break;
            }
        }

        private void BuildBlueprint()
        {
            if (blueprintOrdinal >= searchBudget.BlueprintAttempts)
            {
                Progress.Stage = LogicFirstSearchStage.Exhausted;
                Finish(false, LogicFirstFailureCode.SearchBudgetExhausted,
                    "Blueprint hierarchy exhausted. Last candidate: " +
                    (lastValidation == null
                        ? "not evaluated"
                        : lastValidation.Failure + " - " +
                          lastValidation.Detail));
                return;
            }
            Statistics.BlueprintAttempts++;
            Progress.BlueprintAttempt = blueprintOrdinal + 1;
            var families = LogicBlueprintFamilySelector.Order(
                size, target, seed, familyUsage);
            if (families.Count == 0)
            {
                Reject(LogicFirstFailureCode.NoCompatibleBlueprint);
                return;
            }
            var family = families[blueprintOrdinal % families.Count];
            var familyVariant = blueprintOrdinal / families.Count;
            if (!string.IsNullOrEmpty(previousFamilyId) &&
                !string.Equals(previousFamilyId, family.FamilyId,
                    StringComparison.Ordinal))
                Statistics.FamilySwitches++;
            previousFamilyId = family.FamilyId;
            Statistics.RecordFamilyAttempt(family.FamilyId);
            Progress.FamilyId = family.FamilyId;
            var blueprintSeed = DeterministicRandom.DeriveSeed(
                seed, blueprintOrdinal);
            if (!CertifiedLogicBlueprintConstructor.TryBuild(
                    size, family, blueprintSeed, familyVariant,
                    out fixture))
            {
                Reject(LogicFirstFailureCode.NoCompatibleBlueprint);
                return;
            }
            Progress.BlueprintId = fixture.BlueprintId;
            Progress.Stage = LogicFirstSearchStage.CatPlacement;
        }

        private void ValidateCandidate()
        {
            Statistics.CandidatesChecked++;
            validation = LogicFirstCandidateValidator.Validate(
                size, target, seed, fixture.RegionIds, fixture.Cats,
                fixture.ProtectedCore, solverBudgets, minimumQuality,
                minimumShape, signatures, levelIndex,
                ResolveFamily(fixture));
            lastValidation = validation;
            if (!validation.Accepted)
            {
                if (validation.Failure is
                    LogicFirstFailureCode.DifficultyTooEasy or
                    LogicFirstFailureCode.DifficultyTooHard or
                    LogicFirstFailureCode.R4DependencyChainInsufficient)
                    Statistics.WrongDifficulty++;
                if (validation.Failure ==
                    LogicFirstFailureCode.DifficultyTooEasy ||
                    validation.Failure == LogicFirstFailureCode
                        .R4DependencyChainInsufficient)
                    Statistics.LowerTierLeaks++;
                if (searchBudget.RepairsPerCompletion > 0 &&
                    validation.Failure is
                        LogicFirstFailureCode.NotUnique or
                        LogicFirstFailureCode.DifficultyTooEasy or
                        LogicFirstFailureCode.DifficultyTooHard or
                        LogicFirstFailureCode.R4DependencyChainInsufficient or
                        LogicFirstFailureCode.HumanRulesStalled or
                        LogicFirstFailureCode.QualityBelowMinimum)
                {
                    Progress.Stage = LogicFirstSearchStage.Repair;
                    return;
                }
                Reject(validation.Failure);
                return;
            }
            Statistics.UniqueFound++;
            Progress.Stage = LogicFirstSearchStage.Accepted;
            Result = new LogicFirstGenerationResult(true, validation.Data,
                validation.HumanSolve, validation.Quality,
                LogicFirstFailureCode.None, string.Empty,
                fixture.BlueprintId, validation.Signature, Statistics,
                fixture.FamilyId, fixture.FamilyVersion,
                validation.R4Analysis);
            familyUsage.RecordUse(fixture.FamilyId, fixture.Variant);
            familyUsage.RecordOutcome(validation.R4Analysis, size,
                validation.Data.RegionIds, validation.Data.SolutionCats);
        }

        private void RepairCandidate()
        {
            Statistics.RepairAttempts++;
            Progress.RepairAttempt = 1;
            if (validation.Failure == LogicFirstFailureCode.NotUnique)
            {
                var repaired = ProtectedUniquenessRepair.TryRepair(
                    size, fixture.RegionIds, fixture.Cats,
                    fixture.ProtectedCore, solverBudgets.Unique, seed,
                    searchBudget.RepairsPerCompletion);
                if (repaired.Status ==
                    ProtectedUniquenessRepairStatus.Unique)
                {
                    var checkedRepair = LogicFirstCandidateValidator.Validate(
                        size, target, seed, repaired.RegionIds, fixture.Cats,
                        fixture.ProtectedCore, solverBudgets, minimumQuality,
                        minimumShape, signatures, levelIndex,
                        ResolveFamily(fixture));
                    lastValidation = checkedRepair;
                    if (checkedRepair.Accepted)
                    {
                        validation = checkedRepair;
                        AcceptRepair(fixture.BlueprintId);
                        return;
                    }
                }
            }
            else
            {
                var repaired = LogicFirstGuidedRepair.TryRepair(
                    size, target, seed, fixture.RegionIds, fixture.Cats,
                    fixture.ProtectedCore, validation, solverBudgets,
                    minimumQuality, minimumShape,
                    searchBudget.RepairsPerCompletion, signatures,
                    ResolveFamily(fixture));
                if (repaired.Validation?.Accepted == true &&
                    repaired.Decision is (
                        LogicFirstRepairDecision.CommittedBoundaryRepair or
                        LogicFirstRepairDecision.CommittedBlueprintRebuild))
                {
                    validation = repaired.Validation;
                    AcceptRepair(repaired.Decision.ToString());
                    return;
                }
            }
            Reject(validation.Failure);
        }

        private void AcceptRepair(string blueprintId)
        {
            Statistics.UniqueFound++;
            Progress.Stage = LogicFirstSearchStage.Accepted;
            Result = new LogicFirstGenerationResult(true, validation.Data,
                validation.HumanSolve, validation.Quality,
                LogicFirstFailureCode.None, string.Empty, blueprintId,
                validation.Signature, Statistics, fixture?.FamilyId,
                fixture?.FamilyVersion ?? 0, validation.R4Analysis);
            if (fixture != null)
            {
                familyUsage.RecordUse(fixture.FamilyId, fixture.Variant);
                familyUsage.RecordOutcome(validation.R4Analysis, size,
                    validation.Data.RegionIds,
                    validation.Data.SolutionCats);
            }
        }

        private void Reject(LogicFirstFailureCode failure)
        {
            Statistics.Record(failure);
            if (fixture != null)
                Statistics.RecordFamilyRejection(fixture.FamilyId, failure);
            if (failure == LogicFirstFailureCode.Duplicate && fixture != null)
            {
                familyUsage.RecordDuplicate(fixture.FamilyId);
                Statistics.RecordFamilyDuplicate(fixture.FamilyId);
            }
            Progress.LastFailure = failure;
            blueprintOrdinal++;
            fixture = null;
            validation = null;
            Progress.CatPlacementAttempt = 0;
            Progress.LogicCoreAttempt = 0;
            Progress.RegionCompletionAttempt = 0;
            Progress.RepairAttempt = 0;
            Progress.Stage = LogicFirstSearchStage.Blueprint;
        }

        private bool IsValid() => size >= 6 && size <= 12 &&
            target >= DifficultyRank.R1 && target <= DifficultyRank.R4 &&
            searchBudget.IsValid && solverBudgets.IsValid;

        private void Finish(
            bool success,
            LogicFirstFailureCode failure,
            string detail)
        {
            if (Result != null) return;
            if (failure != LogicFirstFailureCode.None)
                Statistics.Record(failure);
            Progress.LastFailure = failure;
            Result = new LogicFirstGenerationResult(success, null, null, null,
                failure, detail, Progress.BlueprintId, string.Empty,
                Statistics, Progress.FamilyId, 0,
                lastValidation?.R4Analysis);
        }

        private static LogicBlueprintFamilyDefinition ResolveFamily(
            CertifiedLogicBlueprintFixture value) =>
            value != null && LogicBlueprintFamilyRegistry.TryGet(
                value.FamilyId, out var family) ? family : null;
    }
}
