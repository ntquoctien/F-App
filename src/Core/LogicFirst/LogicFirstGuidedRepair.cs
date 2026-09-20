using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum LogicFirstRepairDecision
    {
        NoRepairNeeded,
        CommittedBoundaryRepair,
        CommittedBlueprintRebuild,
        RolledBack,
        NotEligible
    }

    public sealed class LogicFirstRepairResult
    {
        private readonly int[] regions;
        private readonly CellPosition[] cats;
        public LogicFirstRepairDecision Decision { get; }
        public IReadOnlyList<int> RegionIds => regions;
        public IReadOnlyList<CellPosition> Cats => cats;
        public ProtectedLogicCore ProtectedCore { get; }
        public LogicFirstCandidateValidation Validation { get; }
        public int Attempts { get; }

        public LogicFirstRepairResult(
            LogicFirstRepairDecision decision,
            IReadOnlyList<int> regionIds,
            IReadOnlyList<CellPosition> solutionCats,
            ProtectedLogicCore core,
            LogicFirstCandidateValidation validation,
            int attempts)
        {
            Decision = decision;
            regions = regionIds?.ToArray() ?? Array.Empty<int>();
            cats = solutionCats?.ToArray() ?? Array.Empty<CellPosition>();
            ProtectedCore = core;
            Validation = validation;
            Attempts = attempts;
        }
    }

    public static class LogicFirstGuidedRepair
    {
        public static LogicFirstRepairResult TryRepair(
            int size,
            DifficultyRank target,
            int seed,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> sourceCats,
            ProtectedLogicCore protectedCore,
            LogicFirstCandidateValidation before,
            GenerationSolverBudgets budgets,
            float minimumQuality,
            float minimumShape,
            int maximumAttempts,
            ISet<string> existingSignatures = null,
            LogicBlueprintFamilyDefinition family = null)
        {
            if (before == null || sourceRegions == null || sourceCats == null ||
                protectedCore == null || maximumAttempts < 0)
                return Result(LogicFirstRepairDecision.NotEligible,
                    sourceRegions, sourceCats, protectedCore, before, 0);
            if (before.Accepted)
                return Result(LogicFirstRepairDecision.NoRepairNeeded,
                    sourceRegions, sourceCats, protectedCore, before, 0);

            var request = new GenerationRequest(target, size, seed, 0,
                DifficultyMatchMode.Exact);
            if (before.HumanSolve != null &&
                before.ExactCount?.Status == SolutionCountStatus.Unique)
            {
                for (var attempt = 0; attempt < maximumAttempts; attempt++)
                {
                    if (!SolverGuidedDifficultyRepair.TryCreatePlan(
                            size, sourceRegions, sourceCats,
                            before.HumanSolve, request, seed, attempt,
                            out var plan)) continue;
                    if (plan.Moves.Any(move =>
                            protectedCore.IsProtected(move.CellIndex)))
                        continue;
                    var candidate = plan.CandidateRegions.ToArray();
                    var validation = LogicFirstCandidateValidator.Validate(
                        size, target, seed, candidate, sourceCats,
                        protectedCore, budgets, minimumQuality,
                        minimumShape, existingSignatures, 0, family);
                    if (validation.Accepted)
                        return Result(
                            LogicFirstRepairDecision.CommittedBoundaryRepair,
                            candidate, sourceCats, protectedCore, validation,
                            attempt + 1);
                    // Full validator is authoritative; a non-accepted move is
                    // rolled back before the next deterministic plan.
                }
            }

            // Escalation changes the blueprint, so it receives a new core.
            for (var attempt = 0; attempt < maximumAttempts; attempt++)
            {
                var rebuildSeed = DeterministicRandom.DeriveSeed(seed,
                    1000 + attempt);
                CertifiedLogicBlueprintFixture rebuilt;
                var built = family != null
                    ? CertifiedLogicBlueprintConstructor.TryBuild(
                        size, family, rebuildSeed, attempt + 1,
                        out rebuilt)
                    : CertifiedLogicBlueprintConstructor.TryBuild(
                        size, target, rebuildSeed, attempt + 1,
                        out rebuilt);
                if (!built)
                    continue;
                var validation = LogicFirstCandidateValidator.Validate(
                    size, target, seed, rebuilt.RegionIds, rebuilt.Cats,
                    rebuilt.ProtectedCore, budgets, minimumQuality,
                    minimumShape, existingSignatures, 0, family);
                if (validation.Accepted)
                    return Result(
                        LogicFirstRepairDecision.CommittedBlueprintRebuild,
                        rebuilt.RegionIds, rebuilt.Cats,
                        rebuilt.ProtectedCore, validation, attempt + 1);
            }
            return Result(LogicFirstRepairDecision.RolledBack,
                sourceRegions, sourceCats, protectedCore, before,
                maximumAttempts);
        }

        private static LogicFirstRepairResult Result(
            LogicFirstRepairDecision decision,
            IReadOnlyList<int> regions,
            IReadOnlyList<CellPosition> cats,
            ProtectedLogicCore core,
            LogicFirstCandidateValidation validation,
            int attempts) => new(decision, regions, cats, core, validation,
            attempts);
    }
}
