using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public sealed class DefaultGenerationSearchHooks :
        ISolverGuidedSearchHooks, IProductionOptimizationHooks
    {
        private readonly GenerationCandidateEvaluator evaluator;
        private readonly DifficultyGenerationRecipe recipe;
        private readonly RegionConstructionMode constructionMode;
        private readonly bool captureConstructionTrace;
        private readonly bool interleaveLegacyFallback;
        private readonly ProductionGenerationPolicyMode policyMode;
        private readonly bool repairEligibilityEnabled;
        public DifficultyConstructionFeedback ConstructionFeedback { get; }
        public CandidateOutcome LastCandidateOutcome { get; private set; }
        public RepairEligibility LastRepairEligibility { get; private set; }
        public RegionLogicAnalysis LastRegionLogicAnalysis { get; private set; }
        public ProductionGenerationPolicyMode PolicyMode => policyMode;
        public RegionGenerationAlgorithmVersion AlgorithmVersion =>
            policyMode == ProductionGenerationPolicyMode.LegacyOnly
                ? RegionGenerationAlgorithmVersion.Legacy
                : ProductionGenerationPolicy.AlgorithmVersion;
        public bool RepairEligibilityEnabled => repairEligibilityEnabled;
        public RegionConstructionDiagnostics LastConstructionDiagnostics {
            get; private set;
        }

        public DefaultGenerationSearchHooks(
            GenerationCandidateEvaluator evaluator,
            DifficultyGenerationRecipe recipe,
            RegionConstructionMode constructionMode =
                RegionConstructionMode.Legacy,
            bool captureConstructionTrace = false,
            bool interleaveLegacyFallback = false,
            ProductionGenerationPolicyMode? policyMode = null,
            bool repairEligibilityEnabled = false)
        {
            this.evaluator = evaluator ??
                throw new ArgumentNullException(nameof(evaluator));
            this.recipe = recipe;
            this.constructionMode = constructionMode;
            this.captureConstructionTrace = captureConstructionTrace;
            this.interleaveLegacyFallback = interleaveLegacyFallback;
            this.policyMode = policyMode ??
                (interleaveLegacyFallback
                    ? ProductionGenerationPolicyMode.CurrentHybrid
                    : constructionMode == RegionConstructionMode.Legacy
                        ? ProductionGenerationPolicyMode.LegacyOnly
                        : ProductionGenerationPolicyMode.GuidedOnly);
            this.repairEligibilityEnabled = repairEligibilityEnabled;
            ConstructionFeedback = new DifficultyConstructionFeedback(
                recipe.TargetTier);
        }

        public void BeginSolution(int solutionAttempt) =>
            ConstructionFeedback.BeginSolution();

        public CatSolutionGenerationResult GenerateSolution(
            int boardSize,
            int seed,
            SolverLimits limits,
            int solutionAttempt) =>
            CatSolutionGenerator.Generate(boardSize, seed, limits);

        public RegionGenerationResult GenerateRegion(
            int boardSize,
            IReadOnlyList<CellPosition> solutionCats,
            RegionStrategy strategy,
            int seed,
            int maxSteps,
            int solutionAttempt,
            int regionAttempt)
        {
            var effectiveMode = constructionMode;
            var legacyFallbackUsed = false;
            if (constructionMode != RegionConstructionMode.TemplateBypass)
                effectiveMode = ProductionGenerationPolicy.ResolveMode(
                    policyMode, boardSize, recipe.TargetTier,
                    solutionAttempt, ConstructionFeedback,
                    out legacyFallbackUsed);
            var result = SeededRegionGenerator.Generate(
                boardSize,
                solutionCats,
                strategy,
                seed,
                maxSteps,
                recipe,
                effectiveMode,
                captureConstructionTrace,
                ConstructionFeedback,
                legacyFallbackUsed);
            LastConstructionDiagnostics = result.ConstructionDiagnostics;
            return result;
        }

        public void ObserveCompletedCandidate(
            int boardSize,
            IReadOnlyList<int> regions,
            GenerationCandidateEvaluation evaluation,
            GenerationRequest request)
        {
            LastRegionLogicAnalysis = evaluation?.HumanSolve == null ||
                                      regions == null
                ? null
                : RegionLogicAnalyzer.Analyze(
                    boardSize, regions, evaluation.HumanSolve,
                    request?.TargetDifficulty);
            LastCandidateOutcome = CandidateOutcomeClassifier.Classify(
                evaluation, request, LastRegionLogicAnalysis);
            LastRepairEligibility = RepairEligibilityEvaluator.Evaluate(
                evaluation, request, LastConstructionDiagnostics,
                LastRegionLogicAnalysis);
            ConstructionFeedback.Observe(
                evaluation, LastRegionLogicAnalysis, LastCandidateOutcome);
        }

        public bool TryMutate(
            int boardSize,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> solutionCats,
            int seed,
            int solutionAttempt,
            int regionAttempt,
            int mutationAttempt,
            out int[] mutated) =>
            BoundaryMutator.TryMutate(
                boardSize,
                sourceRegions,
                solutionCats,
                seed,
                out mutated);

        public bool TryUniquenessRepair(
            int boardSize,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> targetSolution,
            SolutionCountResult exactCount,
            int seed,
            int repairOrdinal,
            out int[] repaired,
            out GuidedRepairEvidence evidence) =>
            UniquenessGuidedRepair.TryRepair(
                boardSize,
                sourceRegions,
                targetSolution,
                exactCount?.FirstSolution,
                exactCount?.SecondSolution,
                seed,
                repairOrdinal,
                out repaired,
                out evidence);

        public bool TryDifficultyRepair(
            int boardSize,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> targetSolution,
            HumanSolveResult solve,
            GenerationRequest request,
            int seed,
            int repairOrdinal,
            out int[] repaired) =>
            DifficultyGuidedRepair.TryRepair(
                boardSize,
                sourceRegions,
                targetSolution,
                solve,
                request,
                seed,
                repairOrdinal,
                out repaired);

        public bool TrySolverGuidedDifficultyRepair(
            int boardSize,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> targetSolution,
            HumanSolveResult solve,
            GenerationRequest request,
            int seed,
            int repairOrdinal,
            out SolverGuidedRepairPlan plan) =>
            SolverGuidedDifficultyRepair.TryCreatePlan(
                boardSize, sourceRegions, targetSolution, solve, request,
                seed, repairOrdinal, out plan);

        public GenerationCandidateEvaluation EvaluateCandidate(
            IReadOnlyList<int> regionIds,
            IReadOnlyList<CellPosition> solutionCats,
            int solutionSeed,
            RegionStrategy strategy) =>
            evaluator.Evaluate(regionIds, solutionCats, solutionSeed);
    }

    /// <summary>
    /// Resumable deterministic Solution -> Region -> Mutation search.
    /// One Step call performs one bounded work unit, so Editor callers can
    /// advance it once per EditorApplication.update without running the whole
    /// level search in a single frame.
    /// </summary>
    public sealed class LevelGenerationSearch
    {
        private readonly GenerationRequest request;
        private readonly GenerationSolverBudgets solverBudgets;
        private readonly GenerationSearchBudget searchBudget;
        private readonly RegionStrategy fallbackStrategy;
        private readonly RegionStrategyWeight[] strategyWeights;
        private readonly bool allowMutation;
        private readonly IGenerationSearchHooks hooks;
        private readonly HashSet<string> triedSolutions =
            new(StringComparer.Ordinal);
        private readonly int levelSeed;
        private readonly int[] templateRegions;
        private readonly CellPosition[] templateCats;
        private readonly bool useLargeBoardTemplates;

        private int solutionIndex;
        private int regionIndex;
        private int mutationIndex;
        private int currentSolutionSeed;
        private int currentRegionSeed;
        private IReadOnlyList<CellPosition> currentCats;
        private IReadOnlyList<int> currentRegions;
        private IReadOnlyList<int> mutationSource;
        private GenerationCandidateEvaluation repairSourceEvaluation;
        private RegionStrategy currentStrategy;
        private GenerationCandidateEvaluation lastEvaluation;
        private int[] lastEvaluatedRegions;
        private bool currentSolutionWasProductive;
        private int searchOperations;
        private int effectiveRepairLimit;
        private TargetSolutionProbe currentProbe;
        private GenerationCandidatePool candidatePool;
        private bool currentSolutionProbeRecorded;
        private SolverGuidedRepairPlan activeSolverGuidedPlan;

        public GenerationAttemptStatistics Statistics { get; } = new();
        public LevelGenerationSearchProgress Progress { get; } = new();
        public AutomaticGenerationResult Result { get; private set; }
        public GenerationCandidateEvaluation LastCandidateEvaluation =>
            lastEvaluation;
        public IReadOnlyList<int> LastEvaluatedRegions =>
            lastEvaluatedRegions;
        public bool IsComplete => Result != null;
        public GenerationRequest Request => request;
        public int LevelSeed => levelSeed;
        public SolverGuidedRepairOutcome LastSolverGuidedRepair =>
            Progress.LastSolverGuidedRepair;

        public LevelGenerationSearch(
            GenerationRequest request,
            SdkDifficultyTarget sdkDifficulty,
            GenerationSolverBudgets solverBudgets,
            GenerationSearchBudget searchBudget,
            RegionStrategy fallbackStrategy,
            IReadOnlyList<RegionStrategyWeight> strategyWeights = null,
            ISet<string> existingSignatures = null,
            bool allowMutation = true,
            float minimumQualityScore = 0f,
            float minimumRegionShapeScore = 0f,
            IGenerationSearchHooks hooks = null,
            bool useLargeBoardTemplates = true)
        {
            this.request = request;
            this.solverBudgets = solverBudgets;
            this.searchBudget = searchBudget;
            this.fallbackStrategy = fallbackStrategy;
            this.allowMutation = allowMutation;
            this.strategyWeights = CopyWeights(strategyWeights);
            this.useLargeBoardTemplates = useLargeBoardTemplates;
            levelSeed = GenerationSeedHierarchy.LevelSeed(request);

            var allowTemplate = useLargeBoardTemplates &&
                (hooks != null || ProductionGenerationPolicy.TemplateIsBeneficial(
                    request?.BoardSize ?? 0,
                    request?.TargetDifficulty ?? DifficultyRank.R1));
            if (allowTemplate && LargeBoardTemplateLibrary.TryGet(
                    request?.BoardSize ?? 0,
                    request?.TargetDifficulty ?? DifficultyRank.R1,
                    out var sourceTemplateRegions,
                    out var sourceTemplateCats))
            {
                templateRegions = sourceTemplateRegions.ToArray();
                templateCats = sourceTemplateCats.ToArray();
            }

            var evaluator = request == null
                ? null
                : new GenerationCandidateEvaluator(
                    request,
                    sdkDifficulty,
                    solverBudgets,
                    existingSignatures,
                    minimumQualityScore,
                    minimumRegionShapeScore,
                    searchBudget.ExactCountDiagnosticCap);
            this.hooks = hooks ??
                         (evaluator == null
                             ? null
                             : new DefaultGenerationSearchHooks(
                                 evaluator,
                                 DifficultyGenerationRecipe.ForTier(
                                     request.TargetDifficulty,
                                     request.BoardSize),
                                 request.TargetDifficulty <= DifficultyRank.R4
                                     ? RegionConstructionMode.DifficultyGuided
                                     : RegionConstructionMode.Legacy,
                                 false,
                                 false,
                                 request.TargetDifficulty <= DifficultyRank.R4
                                     ? ProductionGenerationPolicyMode
                                         .FinalProductionPolicy
                                     : ProductionGenerationPolicyMode
                                         .LegacyOnly,
                                 request.TargetDifficulty <= DifficultyRank.R4));

            Progress.Stage = LevelSearchStage.GenerateSolution;
            Progress.MaximumSolutionAttempts =
                searchBudget.SolutionAttemptsPerLevel;
            Progress.MaximumRegionAttempts =
                searchBudget.RegionAttemptsPerSolution;
            Progress.MaximumMutationAttempts =
                searchBudget.MutationAttemptsPerRegion;
            Progress.MaximumProbeAttempts =
                searchBudget.ProbeRegionsPerTargetSolution;
            Progress.MaximumUniquenessRepairAttempts =
                searchBudget.UniquenessRepairAttempts;
            Progress.MaximumDifficultyRepairAttempts =
                searchBudget.DifficultyRepairAttempts;

            if (!IsValid(
                    request,
                    solverBudgets,
                    searchBudget,
                    minimumQualityScore,
                    minimumRegionShapeScore,
                    this.hooks))
                CompleteInvalid();
        }

        public void Step()
        {
            if (IsComplete) return;
            if (++searchOperations > searchBudget.MaximumSearchOperations)
            {
                CompleteOperationBudgetExceeded();
                return;
            }
            switch (Progress.Stage)
            {
                case LevelSearchStage.GenerateSolution:
                    GenerateSolution();
                    break;
                case LevelSearchStage.GenerateRegion:
                    GenerateRegion();
                    break;
                case LevelSearchStage.EvaluateRegion:
                    EvaluateCurrent(false);
                    break;
                case LevelSearchStage.GenerateMutation:
                    GenerateMutation();
                    break;
                case LevelSearchStage.EvaluateMutation:
                    EvaluateCurrent(true);
                    break;
                default:
                    CompleteInvalid();
                    break;
            }
            UpdateProgress();
        }

        private void GenerateSolution()
        {
            if (solutionIndex >= searchBudget.SolutionAttemptsPerLevel)
            {
                Statistics.RecordSolutionSearchExhausted();
                Progress.Stage = LevelSearchStage.LevelGenerationExhausted;
                Result = new AutomaticGenerationResult(
                    false,
                    null,
                    lastEvaluation?.HumanSolve,
                    Statistics.SolutionAttemptCount,
                    GenerationFailureCode.LevelGenerationExhausted,
                    null,
                    lastEvaluation?.Evaluation,
                    Statistics,
                    currentStrategy);
                return;
            }

            currentSolutionSeed = GenerationSeedHierarchy.SolutionSeed(
                levelSeed, solutionIndex);
            IReadOnlyList<CellPosition> cats;
            if (solutionIndex == 0 && templateCats != null)
                cats = (CellPosition[])templateCats.Clone();
            else
            {
                var generated = hooks.GenerateSolution(
                    request.BoardSize,
                    currentSolutionSeed,
                    solverBudgets.Solution,
                    solutionIndex);
                if (generated.Status != SolutionGenerationStatus.Success)
                {
                    Statistics.RecordSearchFailure(
                        GenerationFailureCode.SolutionFailed,
                        generated.Status.ToString(),
                        solutionIndex + 1);
                    Statistics.RecordSolutionGenerationAttempt();
                    solutionIndex++;
                    return;
                }
                cats = generated.SolutionCats;
            }

            var signature = BuildSolutionSignature(cats);
            var uniquePattern = triedSolutions.Add(signature);
            Statistics.RecordSolutionAttempt(uniquePattern);
            if (!uniquePattern)
            {
                Statistics.RecordSearchFailure(
                    GenerationFailureCode.SolutionDuplicate,
                    "Cat Solution was already tried in this level search.",
                    solutionIndex + 1);
                solutionIndex++;
                return;
            }

            currentCats = cats;
            (hooks as IProductionOptimizationHooks)?.BeginSolution(
                solutionIndex);
            currentSolutionWasProductive = false;
            currentSolutionProbeRecorded = false;
            currentProbe = new TargetSolutionProbe(
                searchBudget.ProbeRegionsPerTargetSolution);
            candidatePool = new GenerationCandidatePool(
                searchBudget.TopCandidatePoolSize, request);
            regionIndex = 0;
            mutationIndex = 0;
            Progress.Stage = LevelSearchStage.GenerateRegion;
        }

        private void GenerateRegion()
        {
            if (regionIndex >= searchBudget.RegionAttemptsPerSolution)
            {
                Statistics.RecordRegionSearchExhausted();
                solutionIndex++;
                Progress.Stage = LevelSearchStage.GenerateSolution;
                return;
            }

            currentRegionSeed = GenerationSeedHierarchy.RegionSeed(
                currentSolutionSeed, regionIndex);
            currentStrategy = SelectStrategy(currentRegionSeed);
            Statistics.RecordRegionAttempt();

            if (solutionIndex == 0 && regionIndex == 0 &&
                templateRegions != null)
            {
                currentRegions = (int[])templateRegions.Clone();
                Progress.LastConstructionDiagnostics =
                    new RegionConstructionDiagnostics(
                        RegionConstructionMode.TemplateBypass,
                        DifficultyConstructionRecipe.ForTier(
                            request.TargetDifficulty),
                        null);
            }
            else
            {
                var generated = hooks.GenerateRegion(
                    request.BoardSize,
                    currentCats,
                    currentStrategy,
                    currentRegionSeed,
                    request.BoardSize * request.BoardSize * 4,
                    solutionIndex,
                    regionIndex);
                if (generated.Status != RegionGenerationStatus.Success)
                {
                    Statistics.RecordSearchFailure(
                        GenerationFailureCode.RegionFailed,
                        generated.Status.ToString(),
                        solutionIndex + 1,
                        regionIndex + 1);
                    regionIndex++;
                    return;
                }
                currentRegions = generated.RegionIds;
                Progress.LastConstructionDiagnostics =
                    (hooks as IConstructionDiagnosticsProvider)
                    ?.LastConstructionDiagnostics ??
                    generated.ConstructionDiagnostics;
            }

            mutationSource = currentRegions;
            mutationIndex = 0;
            effectiveRepairLimit = searchBudget.MutationAttemptsPerRegion;
            Progress.Stage = LevelSearchStage.EvaluateRegion;
        }

        private void GenerateMutation()
        {
            if (!allowMutation ||
                mutationIndex >= effectiveRepairLimit)
            {
                Statistics.RecordMutationSearchExhausted();
                regionIndex++;
                Progress.Stage = LevelSearchStage.GenerateRegion;
                return;
            }

            var mutationSeed = GenerationSeedHierarchy.MutationSeed(
                currentRegionSeed, mutationIndex);
            Statistics.RecordMutationAttempt();
            var repairOrdinal = mutationIndex;
            var targetGuided = hooks as ITargetGuidedSearchHooks;
            var solverGuided = hooks as ISolverGuidedSearchHooks;
            var repairingDifficulty = IsDifficultyRepairEligible(
                repairSourceEvaluation);
            activeSolverGuidedPlan = null;
            bool succeeded;
            int[] mutated;
            if (solverGuided != null && repairingDifficulty)
            {
                succeeded = solverGuided.TrySolverGuidedDifficultyRepair(
                    request.BoardSize,
                    mutationSource,
                    currentCats,
                    repairSourceEvaluation.HumanSolve,
                    request,
                    mutationSeed,
                    repairOrdinal,
                    out activeSolverGuidedPlan);
                mutated = activeSolverGuidedPlan?.CandidateRegions?.ToArray();
                if (succeeded)
                {
                    Statistics.RecordSolverGuidedProposal(
                        activeSolverGuidedPlan);
                    Progress.LastSolverGuidedRepair =
                        new SolverGuidedRepairOutcome(
                            activeSolverGuidedPlan,
                            SolverGuidedRepairDecision.Proposed,
                            SolverGuidedRollbackReason.None,
                            SolverGuidedLogicalProgressEvaluator.Evaluate(
                                repairSourceEvaluation, request),
                            LogicalProgressState.Invalid,
                            false);
                }
            }
            else if (targetGuided != null && repairingDifficulty)
                succeeded = targetGuided.TryDifficultyRepair(
                    request.BoardSize, mutationSource, currentCats,
                    repairSourceEvaluation.HumanSolve, request,
                    mutationSeed, repairOrdinal, out mutated);
            else if (targetGuided != null &&
                     repairSourceEvaluation?.ExactCount != null)
                succeeded = targetGuided.TryUniquenessRepair(
                        request.BoardSize,
                        mutationSource,
                        currentCats,
                        repairSourceEvaluation.ExactCount,
                        mutationSeed,
                        repairOrdinal,
                        out mutated,
                        out _);
            else
                succeeded = hooks.TryMutate(
                    request.BoardSize,
                    mutationSource,
                    currentCats,
                    mutationSeed,
                    solutionIndex,
                    regionIndex,
                    repairOrdinal,
                    out mutated);
            mutationIndex++;
            if (!succeeded)
                return;

            currentRegions = mutated;
            Progress.Stage = LevelSearchStage.EvaluateMutation;
        }

        private void EvaluateCurrent(bool mutation)
        {
            var evaluatedRegions = currentRegions;
            lastEvaluatedRegions = evaluatedRegions?.ToArray();
            lastEvaluation = hooks.EvaluateCandidate(
                currentRegions,
                currentCats,
                currentSolutionSeed,
                currentStrategy);
            Statistics.RecordExactCount(lastEvaluation?.ExactCount);
            if (!mutation && lastEvaluation != null)
            {
                Statistics.RecordPreRepair(
                    ConstructionTargetDistance.Evaluate(
                        lastEvaluation, request));
                if (hooks is IProductionOptimizationHooks optimization)
                {
                    optimization.ObserveCompletedCandidate(
                        request.BoardSize, evaluatedRegions,
                        lastEvaluation, request);
                    Progress.AlgorithmVersion = optimization.AlgorithmVersion;
                    Progress.ProductionPolicy = optimization.PolicyMode;
                    Progress.CandidateOutcome =
                        optimization.LastCandidateOutcome;
                    Progress.RepairEligibility =
                        optimization.LastRepairEligibility;
                    Progress.LastRegionLogicAnalysis =
                        optimization.LastRegionLogicAnalysis;
                    Statistics.RecordProductionCandidate(
                        Progress.LastConstructionDiagnostics,
                        optimization.LastCandidateOutcome,
                        optimization.LastRepairEligibility,
                        lastEvaluation.HumanSolve?.Status ==
                            HumanSolveStatus.Solved
                            ? lastEvaluation.HumanSolve.ActualDifficulty
                            : null);
                }
            }
            candidatePool?.Add(evaluatedRegions, lastEvaluation);
            Progress.BestCandidate = candidatePool?.BestDescription ?? "None";
            if (lastEvaluation?.ExactCount?.Status ==
                SolutionCountStatus.Unique && lastEvaluation.HumanSolve != null)
                Statistics.RecordDifficultyEvaluation();
            RepairProgress? guidedProgress = null;
            var difficultyRepair = false;
            if (mutation && hooks is ITargetGuidedSearchHooks &&
                repairSourceEvaluation?.ExactCount != null &&
                lastEvaluation?.ExactCount != null)
            {
                difficultyRepair = IsDifficultyRepairEligible(
                    repairSourceEvaluation);
                SolverGuidedRollbackReason rollbackReason =
                    SolverGuidedRollbackReason.None;
                LogicalProgressState beforeState = LogicalProgressState.Invalid;
                LogicalProgressState afterState = LogicalProgressState.Invalid;
                var acceptanceTailFailed =
                    lastEvaluation.Failure ==
                        GenerationFailureCode.QualityBelowMinimum ||
                    lastEvaluation.Failure ==
                        GenerationFailureCode.RegionShapeBelowMinimum ||
                    lastEvaluation.Failure == GenerationFailureCode.Duplicate;
                var solverImproved = !acceptanceTailFailed &&
                    activeSolverGuidedPlan != null &&
                    SolverGuidedLogicalProgressEvaluator.IsImprovement(
                        repairSourceEvaluation, lastEvaluation, request,
                        out beforeState, out afterState, out rollbackReason);
                if (acceptanceTailFailed)
                    rollbackReason =
                        SolverGuidedRollbackReason.EvaluationFailure;
                guidedProgress = difficultyRepair
                    ? activeSolverGuidedPlan != null
                        ? solverImproved
                            ? RepairProgress.Improved
                            : RepairProgress.Worse
                        : lastEvaluation.ExactCount.Status ==
                          SolutionCountStatus.Unique &&
                          DifficultyGuidedRepair.IsCloserToTarget(
                              repairSourceEvaluation.HumanSolve,
                              lastEvaluation.HumanSolve,
                              request)
                            ? RepairProgress.Improved
                            : RepairProgress.Worse
                    : UniquenessGuidedRepair.Classify(
                        repairSourceEvaluation.ExactCount,
                        lastEvaluation.ExactCount);
                Progress.LastRepairProgress = guidedProgress.Value;
                currentProbe?.ObserveRepair(guidedProgress.Value);
                if (difficultyRepair)
                {
                    Statistics.RecordDifficultyRepair(
                        guidedProgress.Value,
                        repairSourceEvaluation.HumanSolve,
                        lastEvaluation.HumanSolve,
                        lastEvaluation.ExactCount);
                    if (activeSolverGuidedPlan != null)
                    {
                        var committed = guidedProgress == RepairProgress.Improved;
                        var outcome = new SolverGuidedRepairOutcome(
                            activeSolverGuidedPlan,
                            committed
                                ? SolverGuidedRepairDecision.Committed
                                : SolverGuidedRepairDecision.RolledBack,
                            committed
                                ? SolverGuidedRollbackReason.None
                                : rollbackReason,
                            beforeState,
                            afterState,
                            lastEvaluation.ExactCount.Status ==
                                SolutionCountStatus.Unique);
                        Progress.LastSolverGuidedRepair = outcome;
                        Statistics.RecordSolverGuidedOutcome(outcome);
                    }
                }
                else
                    Statistics.RecordRepairProgress(guidedProgress.Value);
                if (guidedProgress == RepairProgress.UniqueReached &&
                    !currentSolutionWasProductive)
                {
                    currentSolutionWasProductive = true;
                    Statistics.RecordProductiveTargetSolution();
                }
            }
            if (lastEvaluation == null)
            {
                Statistics.Record(
                    GenerationFailureCode.HumanInternalError,
                    null,
                    "Candidate evaluator returned null.",
                    solutionIndex + 1,
                    regionIndex + 1,
                    mutation ? mutationIndex : 0);
                Progress.CurrentFailure =
                    GenerationFailureCode.HumanInternalError;
            }
            else if (lastEvaluation.Accepted)
            {
                Statistics.RecordAccepted(
                    lastEvaluation.HumanSolve,
                    solutionIndex + 1,
                    regionIndex + 1,
                    mutation ? mutationIndex : 0);
                Progress.Stage = LevelSearchStage.Accepted;
                Progress.CurrentFailure = GenerationFailureCode.None;
                Result = new AutomaticGenerationResult(
                    true,
                    lastEvaluation.Data,
                    lastEvaluation.HumanSolve,
                    Statistics.SolutionAttemptCount,
                    GenerationFailureCode.None,
                    lastEvaluation.Signature,
                    lastEvaluation.Evaluation,
                    Statistics,
                    currentStrategy);
                return;
            }
            else
            {
                Statistics.Record(
                    lastEvaluation.Failure,
                    lastEvaluation.HumanSolve,
                    lastEvaluation.Detail,
                    solutionIndex + 1,
                    regionIndex + 1,
                    mutation ? mutationIndex : 0);
                Progress.CurrentFailure = lastEvaluation.Failure;
            }

            if (!mutation)
            {
                repairSourceEvaluation = lastEvaluation;
                mutationSource = evaluatedRegions;
                currentProbe?.Observe(lastEvaluation?.ExactCount);
                if (!currentSolutionProbeRecorded)
                {
                    currentSolutionProbeRecorded = true;
                    Statistics.RecordTargetSolutionProbed();
                }
                effectiveRepairLimit = hooks is ITargetGuidedSearchHooks
                    ? ResolveRepairLimit(lastEvaluation)
                    : searchBudget.MutationAttemptsPerRegion;
            }
            else if (guidedProgress.HasValue)
            {
                var repairProgress = guidedProgress.Value;
                Progress.LastRepairProgress = repairProgress;
                if (difficultyRepair)
                    Progress.DifficultyRepairAttempt = mutationIndex;
                if (repairProgress == RepairProgress.Improved ||
                    repairProgress == RepairProgress.UniqueReached)
                {
                    mutationSource = evaluatedRegions;
                    repairSourceEvaluation = lastEvaluation;
                    effectiveRepairLimit = Math.Max(
                        effectiveRepairLimit,
                        ResolveRepairLimit(lastEvaluation));
                }
                else
                    currentRegions = mutationSource;
            }

            Progress.SolutionCountCategory = ClassifySolutionCount(
                lastEvaluation?.ExactCount);

            Progress.Stage = allowMutation &&
                             mutationIndex <
                             effectiveRepairLimit
                ? LevelSearchStage.GenerateMutation
                : AdvanceAfterMutationExhaustion();
        }

        private int ResolveRepairLimit(GenerationCandidateEvaluation value)
        {
            if (value?.ExactCount?.Status == SolutionCountStatus.Multiple)
                return AdaptiveRepairBudgetPolicy.ForUniqueness(
                    value.ExactCount,
                    searchBudget.UniquenessRepairAttempts);
            if (IsDifficultyRepairEligible(value))
            {
                if (hooks is IProductionOptimizationHooks optimization &&
                    optimization.RepairEligibilityEnabled)
                    return RepairEligibilityEvaluator.ResolveRepairLimit(
                        optimization.LastRepairEligibility,
                        searchBudget.DifficultyRepairAttempts);
                return AdaptiveRepairBudgetPolicy.ForDifficulty(
                    value.HumanSolve,
                    request,
                    searchBudget.DifficultyRepairAttempts);
            }
            return 0;
        }

        private bool IsDifficultyRepairEligible(
            GenerationCandidateEvaluation value)
        {
            if (!SolverGuidedRepairEligibility.IsEligible(value, request))
                return false;
            if (hooks is IProductionOptimizationHooks optimization &&
                optimization.RepairEligibilityEnabled)
                return optimization.LastRepairEligibility ==
                           RepairEligibility.HighPotential ||
                       optimization.LastRepairEligibility ==
                           RepairEligibility.MediumPotential;
            return true;
        }

        private static SolutionCountCategory ClassifySolutionCount(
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

        private LevelSearchStage AdvanceAfterMutationExhaustion()
        {
            Statistics.RecordMutationSearchExhausted();
            if (currentProbe?.IsLowPotential == true)
            {
                var remaining = Math.Max(
                    0,
                    searchBudget.RegionAttemptsPerSolution - regionIndex - 1);
                Statistics.RecordTargetSolutionRejectedEarly(remaining);
                Statistics.RecordSearchFailure(
                    GenerationFailureCode.TargetSolutionLowPotential,
                    $"Probe {currentProbe.Samples}/" +
                    $"{searchBudget.ProbeRegionsPerTargetSolution}: all " +
                    ">=11 solutions and no improving repair.",
                    solutionIndex + 1,
                    regionIndex + 1,
                    mutationIndex);
                solutionIndex++;
                return LevelSearchStage.GenerateSolution;
            }
            regionIndex++;
            return LevelSearchStage.GenerateRegion;
        }

        private RegionStrategy SelectStrategy(int regionSeed)
        {
            if (strategyWeights.Length == 0) return fallbackStrategy;
            return WeightedRegionStrategySelector.TrySelect(
                strategyWeights,
                new DeterministicRandom(regionSeed),
                out var selected)
                ? selected
                : fallbackStrategy;
        }

        private void UpdateProgress()
        {
            Progress.SolutionAttempt = Math.Min(
                solutionIndex + 1,
                searchBudget.SolutionAttemptsPerLevel);
            Progress.RegionAttempt = currentCats == null
                ? 0
                : Math.Min(
                    regionIndex + 1,
                    searchBudget.RegionAttemptsPerSolution);
            Progress.MutationAttempt = Math.Min(
                mutationIndex,
                effectiveRepairLimit);
            Progress.MaximumMutationAttempts = effectiveRepairLimit;
            Progress.ProbeAttempt = Math.Min(
                currentProbe?.Samples ?? 0,
                searchBudget.ProbeRegionsPerTargetSolution);
            Progress.SearchOperations = searchOperations;
            Progress.TotalCandidates = Statistics.TotalAttempts;
            Progress.Strategy = currentStrategy;
        }

        private void CompleteInvalid()
        {
            Statistics.RecordSearchFailure(
                GenerationFailureCode.InvalidRequest,
                "Search request, budgets, thresholds or hooks are invalid.");
            Progress.Stage = LevelSearchStage.Invalid;
            Progress.CurrentFailure = GenerationFailureCode.InvalidRequest;
            Result = new AutomaticGenerationResult(
                false,
                null,
                null,
                0,
                GenerationFailureCode.InvalidRequest,
                null,
                null,
                Statistics,
                fallbackStrategy);
        }

        private void CompleteOperationBudgetExceeded()
        {
            Statistics.RecordSearchFailure(
                GenerationFailureCode.SearchOperationBudgetExceeded,
                $"Used {searchOperations - 1}/" +
                $"{searchBudget.MaximumSearchOperations} deterministic operations.");
            Progress.Stage = LevelSearchStage.LevelGenerationExhausted;
            Progress.CurrentFailure =
                GenerationFailureCode.SearchOperationBudgetExceeded;
            Result = new AutomaticGenerationResult(
                false,
                null,
                lastEvaluation?.HumanSolve,
                Statistics.SolutionAttemptCount,
                GenerationFailureCode.SearchOperationBudgetExceeded,
                null,
                lastEvaluation?.Evaluation,
                Statistics,
                currentStrategy);
        }

        private static bool IsValid(
            GenerationRequest request,
            GenerationSolverBudgets solverBudgets,
            GenerationSearchBudget searchBudget,
            float minimumQualityScore,
            float minimumRegionShapeScore,
            IGenerationSearchHooks hooks) =>
            request != null && request.IsValid &&
            solverBudgets.IsValid && searchBudget.IsValid &&
            minimumQualityScore >= 0f && minimumQualityScore <= 1f &&
            minimumRegionShapeScore >= 0f &&
            minimumRegionShapeScore <= 1f && hooks != null;

        private static RegionStrategyWeight[] CopyWeights(
            IReadOnlyList<RegionStrategyWeight> source)
        {
            if (source == null || source.Count == 0)
                return Array.Empty<RegionStrategyWeight>();
            var result = new List<RegionStrategyWeight>();
            for (var i = 0; i < source.Count; i++)
            {
                var entry = source[i];
                if (entry != null && entry.weight > 0)
                    result.Add(new RegionStrategyWeight(
                        entry.strategy, entry.weight));
            }
            return result.ToArray();
        }

        public static string BuildSolutionSignature(
            IReadOnlyList<CellPosition> cats)
        {
            if (cats == null) return string.Empty;
            return string.Join(
                ";",
                cats.OrderBy(cat => cat.Row)
                    .ThenBy(cat => cat.Col)
                    .Select(cat => $"{cat.Row}:{cat.Col}"));
        }
    }
}
