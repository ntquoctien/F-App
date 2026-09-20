using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Meowdoku.Generation
{
    public enum CalibrationLabelSource
    {
        Designer,
        Player
    }

    public enum PerceivedDifficultyClass
    {
        PerceivedR4,
        PerceivedR5
    }

    public enum DifficultyV3CalibrationStatus
    {
        Uncalibrated,
        ProvisionalDesigner,
        PlayerValidated
    }

    public enum DifficultyV3Feature
    {
        MainlineStepsPerBoardSize,
        MainlineEliminationsPerInitialCandidate,
        SuccessfulAssumptionsPerFirstStallCandidate,
        ContradictionProofPerBranchStartCandidate,
        AmbiguityPersistence
    }

    public sealed class PairwiseDifficultyLabel
    {
        public string FirstRecordId { get; }
        public string SecondRecordId { get; }
        public string HarderRecordId { get; }
        public CalibrationLabelSource Source { get; }
        public string RaterId { get; }

        public PairwiseDifficultyLabel(
            string firstRecordId,
            string secondRecordId,
            string harderRecordId,
            CalibrationLabelSource source,
            string raterId)
        {
            FirstRecordId = firstRecordId ?? string.Empty;
            SecondRecordId = secondRecordId ?? string.Empty;
            HarderRecordId = harderRecordId ?? string.Empty;
            Source = source;
            RaterId = raterId ?? string.Empty;
        }
    }

    public sealed class DifficultyBoundaryLabel
    {
        public string RecordId { get; }
        public PerceivedDifficultyClass DifficultyClass { get; }
        public CalibrationLabelSource Source { get; }
        public string RaterId { get; }

        public DifficultyBoundaryLabel(
            string recordId,
            PerceivedDifficultyClass difficultyClass,
            CalibrationLabelSource source,
            string raterId)
        {
            RecordId = recordId ?? string.Empty;
            DifficultyClass = difficultyClass;
            Source = source;
            RaterId = raterId ?? string.Empty;
        }
    }

    public sealed class PlaytestOutcome
    {
        public string RecordId { get; }
        public CalibrationLabelSource Source { get; }
        public string RaterId { get; }
        public int? SolveTimeSeconds { get; }
        public int? WrongPlacements { get; }
        public int? HintsUsed { get; }
        public bool? Completed { get; }
        public bool? Abandoned { get; }
        public int? SubjectiveDifficulty1To5 { get; }

        public PlaytestOutcome(
            string recordId,
            CalibrationLabelSource source,
            string raterId,
            int? solveTimeSeconds = null,
            int? wrongPlacements = null,
            int? hintsUsed = null,
            bool? completed = null,
            bool? abandoned = null,
            int? subjectiveDifficulty1To5 = null)
        {
            RecordId = recordId ?? string.Empty;
            Source = source;
            RaterId = raterId ?? string.Empty;
            SolveTimeSeconds = solveTimeSeconds;
            WrongPlacements = wrongPlacements;
            HintsUsed = hintsUsed;
            Completed = completed;
            Abandoned = abandoned;
            SubjectiveDifficulty1To5 = subjectiveDifficulty1To5;
        }
    }

    public sealed class CalibrationLabelSet
    {
        public IReadOnlyList<PairwiseDifficultyLabel> Pairwise { get; }
        public IReadOnlyList<DifficultyBoundaryLabel> Boundary { get; }
        public IReadOnlyList<PlaytestOutcome> Outcomes { get; }

        public CalibrationLabelSet(
            IReadOnlyList<PairwiseDifficultyLabel> pairwise,
            IReadOnlyList<DifficultyBoundaryLabel> boundary,
            IReadOnlyList<PlaytestOutcome> outcomes = null)
        {
            Pairwise = (pairwise ?? Array.Empty<PairwiseDifficultyLabel>()).ToArray();
            Boundary = (boundary ?? Array.Empty<DifficultyBoundaryLabel>()).ToArray();
            Outcomes = (outcomes ?? Array.Empty<PlaytestOutcome>()).ToArray();
        }
    }

    public sealed class CalibrationLabelValidationResult
    {
        public bool IsValid => Errors.Count == 0;
        public IReadOnlyList<string> Errors { get; }
        public IReadOnlyList<PairwiseDifficultyLabel> Pairwise { get; }
        public IReadOnlyList<DifficultyBoundaryLabel> Boundary { get; }
        public IReadOnlyList<PlaytestOutcome> Outcomes { get; }

        public CalibrationLabelValidationResult(
            IEnumerable<string> errors,
            IEnumerable<PairwiseDifficultyLabel> pairwise,
            IEnumerable<DifficultyBoundaryLabel> boundary,
            IEnumerable<PlaytestOutcome> outcomes)
        {
            Errors = errors.OrderBy(value => value, StringComparer.Ordinal).ToArray();
            Pairwise = pairwise.ToArray();
            Boundary = boundary.ToArray();
            Outcomes = outcomes.ToArray();
        }
    }

    public static class DifficultyV3LabelValidator
    {
        public static CalibrationLabelValidationResult Validate(
            IReadOnlyList<DifficultyObservabilityRecord> records,
            CalibrationLabelSet labels)
        {
            records ??= Array.Empty<DifficultyObservabilityRecord>();
            labels ??= new CalibrationLabelSet(null, null);
            var errors = new List<string>();
            var byId = new Dictionary<string, DifficultyObservabilityRecord>(
                StringComparer.Ordinal);
            foreach (var record in records.OrderBy(value => value.RecordId,
                         StringComparer.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(record.RecordId))
                    errors.Add("RecordId is empty.");
                else if (!byId.TryAdd(record.RecordId, record))
                    errors.Add($"Duplicate RecordId: {record.RecordId}.");
            }

            var normalizedPairs = new List<PairwiseDifficultyLabel>();
            var pairOutcomes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var label in labels.Pairwise)
            {
                if (!IsIndependent(label.RaterId))
                {
                    errors.Add($"Pair label has no independent rater: {label.FirstRecordId}/{label.SecondRecordId}.");
                    continue;
                }
                if (!TryGetComplexRecord(byId, label.FirstRecordId, errors) ||
                    !TryGetComplexRecord(byId, label.SecondRecordId, errors))
                    continue;
                if (label.FirstRecordId == label.SecondRecordId)
                {
                    errors.Add($"Self comparison: {label.FirstRecordId}.");
                    continue;
                }
                if (label.HarderRecordId != label.FirstRecordId &&
                    label.HarderRecordId != label.SecondRecordId)
                {
                    errors.Add($"Harder record is not in pair: {label.HarderRecordId}.");
                    continue;
                }
                var first = string.CompareOrdinal(
                    label.FirstRecordId, label.SecondRecordId) < 0
                    ? label.FirstRecordId
                    : label.SecondRecordId;
                var second = first == label.FirstRecordId
                    ? label.SecondRecordId
                    : label.FirstRecordId;
                var key = first + "\u001f" + second + "\u001f" + label.RaterId;
                if (pairOutcomes.TryGetValue(key, out var harder))
                {
                    if (harder != label.HarderRecordId)
                        errors.Add($"Conflicting pair label: {first}/{second}/{label.RaterId}.");
                    continue;
                }
                pairOutcomes[key] = label.HarderRecordId;
                normalizedPairs.Add(new PairwiseDifficultyLabel(
                    first, second, label.HarderRecordId,
                    label.Source, label.RaterId));
            }

            var normalizedBoundary = new List<DifficultyBoundaryLabel>();
            var boundaryValues = new Dictionary<string, PerceivedDifficultyClass>(
                StringComparer.Ordinal);
            foreach (var label in labels.Boundary)
            {
                if (!IsIndependent(label.RaterId))
                {
                    errors.Add($"Boundary label has no independent rater: {label.RecordId}.");
                    continue;
                }
                if (!TryGetComplexRecord(byId, label.RecordId, errors)) continue;
                var key = label.RecordId + "\u001f" + label.RaterId;
                if (boundaryValues.TryGetValue(key, out var value))
                {
                    if (value != label.DifficultyClass)
                        errors.Add($"Conflicting boundary label: {label.RecordId}/{label.RaterId}.");
                    continue;
                }
                boundaryValues[key] = label.DifficultyClass;
                normalizedBoundary.Add(label);
            }

            var outcomes = new List<PlaytestOutcome>();
            foreach (var outcome in labels.Outcomes)
            {
                if (!IsIndependent(outcome.RaterId))
                    errors.Add($"Outcome has no independent rater: {outcome.RecordId}.");
                else if (!byId.ContainsKey(outcome.RecordId))
                    errors.Add($"Unknown outcome record: {outcome.RecordId}.");
                else if (outcome.SubjectiveDifficulty1To5 is < 1 or > 5)
                    errors.Add($"Subjective difficulty is outside 1..5: {outcome.RecordId}.");
                else if (outcome.SolveTimeSeconds < 0 ||
                         outcome.WrongPlacements < 0 || outcome.HintsUsed < 0)
                    errors.Add($"Outcome contains a negative value: {outcome.RecordId}.");
                else outcomes.Add(outcome);
            }
            return new CalibrationLabelValidationResult(
                errors, normalizedPairs.OrderBy(PairKey, StringComparer.Ordinal),
                normalizedBoundary.OrderBy(value => value.RecordId,
                    StringComparer.Ordinal).ThenBy(value => value.RaterId,
                    StringComparer.Ordinal),
                outcomes.OrderBy(value => value.RecordId, StringComparer.Ordinal));
        }

        private static bool TryGetComplexRecord(
            IReadOnlyDictionary<string, DifficultyObservabilityRecord> byId,
            string id,
            ICollection<string> errors)
        {
            if (!byId.TryGetValue(id ?? string.Empty, out var record))
            {
                errors.Add($"Unknown record: {id}.");
                return false;
            }
            if (!record.HumanComplexityAvailable)
            {
                errors.Add($"Human complexity is unavailable: {id}.");
                return false;
            }
            return true;
        }

        private static bool IsIndependent(string raterId) =>
            !string.IsNullOrWhiteSpace(raterId) &&
            !string.Equals(raterId, "agent", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(raterId, "automatic", StringComparison.OrdinalIgnoreCase);
        private static string PairKey(PairwiseDifficultyLabel value) =>
            value.FirstRecordId + "\u001f" + value.SecondRecordId + "\u001f" + value.RaterId;
    }

    public sealed class DifficultyV3NormalizedVector
    {
        private readonly int[] values;
        public int NormalizationVersion { get; }
        public int this[DifficultyV3Feature feature] => values[(int)feature];
        public IReadOnlyList<int> Values => (int[])values.Clone();

        public DifficultyV3NormalizedVector(int normalizationVersion, int[] values)
        {
            NormalizationVersion = normalizationVersion;
            this.values = (int[])(values ?? throw new ArgumentNullException(nameof(values))).Clone();
            if (this.values.Length != Enum.GetValues(typeof(DifficultyV3Feature)).Length)
                throw new ArgumentException("Feature vector length is invalid.", nameof(values));
        }
    }

    public static class DifficultyV3Normalizer
    {
        public const int CandidateNormalizationVersion = 1;

        public static DifficultyV3NormalizedVector Normalize(
            DifficultyObservabilityRecord record)
        {
            if (record?.Observability == null) return null;
            var player = record.Observability.PlayerMetrics;
            var firstStallCandidates = player.FirstStall?.OpenCandidateCount ?? 0;
            var branchCandidateTotal = record.Observability.Contradictions
                .Sum(value => value.CandidatesAtBranchStart);
            var values = new int[5];
            values[(int)DifficultyV3Feature.MainlineStepsPerBoardSize] =
                RatioBasisPoints(player.MainlineStepCount, record.BoardSize);
            values[(int)DifficultyV3Feature.MainlineEliminationsPerInitialCandidate] =
                RatioBasisPoints(player.MainlineCandidateEliminationCount,
                    player.InitialCandidateCount);
            values[(int)DifficultyV3Feature.SuccessfulAssumptionsPerFirstStallCandidate] =
                RatioBasisPoints(player.SuccessfulMainlineAssumptionCount,
                    firstStallCandidates);
            values[(int)DifficultyV3Feature.ContradictionProofPerBranchStartCandidate] =
                RatioBasisPoints(player.ContradictionProofLengthTotal,
                    branchCandidateTotal);
            values[(int)DifficultyV3Feature.AmbiguityPersistence] =
                RatioBasisPoints(player.AmbiguityAreaRaw,
                    (long)player.InitialCandidateCount *
                    player.AmbiguityStepDenominator);
            return new DifficultyV3NormalizedVector(
                CandidateNormalizationVersion, values);
        }

        public static int RatioBasisPoints(long numerator, long denominator)
        {
            if (numerator <= 0 || denominator <= 0) return 0;
            var scaled = (numerator * 10000L + denominator / 2L) / denominator;
            return (int)Math.Max(0, Math.Min(10000, scaled));
        }
    }

    public sealed class DifficultyV3MetricWeight
    {
        public DifficultyV3Feature Feature { get; }
        public int WeightBasisPoints { get; }
        public DifficultyV3MetricWeight(
            DifficultyV3Feature feature, int weightBasisPoints)
        {
            Feature = feature;
            WeightBasisPoints = weightBasisPoints;
        }
    }

    public sealed class DifficultyV3CalibrationProfile
    {
        public const int CandidateProfileVersion = 3;
        public string ProfileId { get; }
        public int ProfileVersion => CandidateProfileVersion;
        public DifficultyV3CalibrationStatus CalibrationStatus { get; }
        public int R5ThresholdBasisPoints { get; }
        public IReadOnlyList<DifficultyV3MetricWeight> MetricWeights { get; }
        public int NormalizationVersion { get; }
        public string CalibrationDatasetId { get; }
        public string CalibrationDateUtc { get; }
        public int MetricsSchemaVersion { get; }
        public int MinimumSupportedBoardSize { get; }
        public int MaximumCalibratedBoardSize { get; }
        public string ApprovalId { get; }
        public bool IsActivatable => false;

        public DifficultyV3CalibrationProfile(
            string profileId,
            DifficultyV3CalibrationStatus status,
            int thresholdBasisPoints,
            IReadOnlyList<DifficultyV3MetricWeight> weights,
            int normalizationVersion,
            string datasetId,
            string calibrationDateUtc,
            int metricsSchemaVersion,
            int minimumBoardSize,
            int maximumBoardSize,
            string approvalId)
        {
            ProfileId = profileId ?? string.Empty;
            CalibrationStatus = status;
            R5ThresholdBasisPoints = thresholdBasisPoints;
            MetricWeights = (weights ?? Array.Empty<DifficultyV3MetricWeight>())
                .OrderBy(value => value.Feature).ToArray();
            NormalizationVersion = normalizationVersion;
            CalibrationDatasetId = datasetId ?? string.Empty;
            CalibrationDateUtc = calibrationDateUtc ?? string.Empty;
            MetricsSchemaVersion = metricsSchemaVersion;
            MinimumSupportedBoardSize = minimumBoardSize;
            MaximumCalibratedBoardSize = maximumBoardSize;
            ApprovalId = approvalId ?? string.Empty;
        }

        public int Score(DifficultyV3NormalizedVector vector)
        {
            if (vector == null || MetricWeights.Sum(value => value.WeightBasisPoints) != 10000)
                return 0;
            long total = 0;
            foreach (var weight in MetricWeights)
                total += (long)vector[weight.Feature] * weight.WeightBasisPoints;
            return (int)Math.Max(0, Math.Min(10000, (total + 5000) / 10000));
        }

        public bool IsAnalyticalR5(int scoreBasisPoints) =>
            scoreBasisPoints >= R5ThresholdBasisPoints;
    }

    public sealed class DifficultyV3CalibrationGatePolicy
    {
        public int MinimumLabelledSignatures { get; }
        public int MinimumBoardSizes { get; }
        public int MinimumStrategies { get; }
        public int MinimumValidationComparisons { get; }
        public int MinimumValidationAccuracyBasisPoints { get; }
        public int MaximumAbsoluteBoardSizeCorrelationBasisPoints { get; }
        public int MaximumLeaveOneSizeThresholdSpread { get; }
        public int MinimumR5ShareBasisPoints { get; }
        public int MaximumR5ShareBasisPoints { get; }
        public int MinimumPlayerBoundaryLabels { get; }
        public string ApprovalId { get; }

        public DifficultyV3CalibrationGatePolicy(
            int minimumLabelledSignatures = 30,
            int minimumBoardSizes = 2,
            int minimumStrategies = 2,
            int minimumValidationComparisons = 5,
            int minimumValidationAccuracyBasisPoints = 6500,
            int maximumAbsoluteBoardSizeCorrelationBasisPoints = 3500,
            int maximumLeaveOneSizeThresholdSpread = 1200,
            int minimumR5ShareBasisPoints = 500,
            int maximumR5ShareBasisPoints = 4000,
            int minimumPlayerBoundaryLabels = 20,
            string approvalId = null)
        {
            MinimumLabelledSignatures = minimumLabelledSignatures;
            MinimumBoardSizes = minimumBoardSizes;
            MinimumStrategies = minimumStrategies;
            MinimumValidationComparisons = minimumValidationComparisons;
            MinimumValidationAccuracyBasisPoints = minimumValidationAccuracyBasisPoints;
            MaximumAbsoluteBoardSizeCorrelationBasisPoints = maximumAbsoluteBoardSizeCorrelationBasisPoints;
            MaximumLeaveOneSizeThresholdSpread = maximumLeaveOneSizeThresholdSpread;
            MinimumR5ShareBasisPoints = minimumR5ShareBasisPoints;
            MaximumR5ShareBasisPoints = maximumR5ShareBasisPoints;
            MinimumPlayerBoundaryLabels = minimumPlayerBoundaryLabels;
            ApprovalId = approvalId ?? string.Empty;
        }
    }

    public sealed class CalibrationGateResult
    {
        public string Gate { get; }
        public bool Passed { get; }
        public string Detail { get; }
        public CalibrationGateResult(string gate, bool passed, string detail)
        {
            Gate = gate ?? string.Empty;
            Passed = passed;
            Detail = detail ?? string.Empty;
        }
    }

    public sealed class CalibrationCorrelation
    {
        public string First { get; }
        public string Second { get; }
        public int AbsoluteCorrelationBasisPoints { get; }
        public bool DoubleCountRisk { get; }
        public CalibrationCorrelation(string first, string second, int correlation, bool risk)
        {
            First = first;
            Second = second;
            AbsoluteCorrelationBasisPoints = correlation;
            DoubleCountRisk = risk;
        }
    }

    public sealed class DifficultyV3CalibrationResult
    {
        public DifficultyV3CalibrationStatus Status { get; }
        public string DatasetId { get; }
        public DifficultyV3CalibrationProfile FrozenProfile { get; }
        public IReadOnlyList<CalibrationGateResult> Gates { get; }
        public IReadOnlyList<CalibrationCorrelation> Correlations { get; }
        public int PairwiseValidationAccuracyBasisPoints { get; }
        public int BoundaryValidationAccuracyBasisPoints { get; }
        public int BoardSizeCorrelationBasisPoints { get; }
        public int LeaveOneSizeThresholdSpread { get; }
        public int R5ShareBasisPoints { get; }
        public IReadOnlyList<string> Errors { get; }

        public DifficultyV3CalibrationResult(
            DifficultyV3CalibrationStatus status,
            string datasetId,
            DifficultyV3CalibrationProfile profile,
            IEnumerable<CalibrationGateResult> gates,
            IEnumerable<CalibrationCorrelation> correlations,
            int pairwiseAccuracy,
            int boundaryAccuracy,
            int boardCorrelation,
            int thresholdSpread,
            int r5Share,
            IEnumerable<string> errors)
        {
            Status = status;
            DatasetId = datasetId ?? string.Empty;
            FrozenProfile = profile;
            Gates = gates.ToArray();
            Correlations = correlations.ToArray();
            PairwiseValidationAccuracyBasisPoints = pairwiseAccuracy;
            BoundaryValidationAccuracyBasisPoints = boundaryAccuracy;
            BoardSizeCorrelationBasisPoints = boardCorrelation;
            LeaveOneSizeThresholdSpread = thresholdSpread;
            R5ShareBasisPoints = r5Share;
            Errors = errors.OrderBy(value => value, StringComparer.Ordinal).ToArray();
        }
    }

    public static class DifficultyV3CalibrationEngine
    {
        private const int ValidationModulo = 5;

        public static DifficultyV3CalibrationResult Analyze(
            IReadOnlyList<DifficultyObservabilityRecord> sourceRecords,
            CalibrationLabelSet labels,
            DifficultyV3CalibrationGatePolicy policy,
            string calibrationDateUtc = "")
        {
            sourceRecords ??= Array.Empty<DifficultyObservabilityRecord>();
            policy ??= new DifficultyV3CalibrationGatePolicy();
            var records = sourceRecords
                .Where(value => value != null)
                .GroupBy(value => value.CanonicalLevelSignature,
                    StringComparer.Ordinal)
                .Select(group => group.OrderBy(value => value.RecordId,
                    StringComparer.Ordinal).First())
                .OrderBy(value => value.RecordId, StringComparer.Ordinal)
                .ToArray();
            var datasetId = BuildDatasetId(records);
            var validation = DifficultyV3LabelValidator.Validate(records, labels);
            var errors = validation.Errors.ToList();
            var gates = new List<CalibrationGateResult>();
            if (!validation.IsValid)
                return Uncalibrated(datasetId, gates, errors, records);

            var byId = records.ToDictionary(value => value.RecordId,
                StringComparer.Ordinal);
            var vectors = records.Where(value => value.HumanComplexityAvailable)
                .ToDictionary(value => value.RecordId,
                    DifficultyV3Normalizer.Normalize, StringComparer.Ordinal);
            var labelledIds = validation.Pairwise
                .SelectMany(value => new[] { value.FirstRecordId, value.SecondRecordId })
                .Concat(validation.Boundary.Select(value => value.RecordId))
                .Distinct(StringComparer.Ordinal).ToArray();
            var labelledSignatures = labelledIds
                .Where(byId.ContainsKey)
                .Select(id => byId[id].CanonicalLevelSignature)
                .Distinct(StringComparer.Ordinal).Count();
            var sizes = labelledIds.Where(byId.ContainsKey)
                .Select(id => byId[id].BoardSize).Distinct().Count();
            var strategies = labelledIds.Where(byId.ContainsKey)
                .Select(id => byId[id].Strategy).Distinct(StringComparer.Ordinal).Count();
            Gate(gates, "independent-label-count",
                labelledSignatures >= policy.MinimumLabelledSignatures,
                $"{labelledSignatures}/{policy.MinimumLabelledSignatures} labelled signatures");
            Gate(gates, "board-size-coverage", sizes >= policy.MinimumBoardSizes,
                $"{sizes}/{policy.MinimumBoardSizes} board sizes");
            Gate(gates, "strategy-coverage", strategies >= policy.MinimumStrategies,
                $"{strategies}/{policy.MinimumStrategies} strategies");
            Gate(gates, "boundary-labels", validation.Boundary.Count > 0,
                $"{validation.Boundary.Count} boundary labels");
            Gate(gates, "policy-approval", !string.IsNullOrWhiteSpace(policy.ApprovalId),
                string.IsNullOrWhiteSpace(policy.ApprovalId)
                    ? "Gate policy has not been approved by the product owner."
                    : policy.ApprovalId);
            if (gates.Any(value => !value.Passed))
                return Uncalibrated(datasetId, gates, errors, records);

            var trainIds = records.Where(value => !IsValidationSignature(
                    value.CanonicalLevelSignature))
                .Select(value => value.RecordId).ToHashSet(StringComparer.Ordinal);
            var validationIds = records.Where(value => IsValidationSignature(
                    value.CanonicalLevelSignature))
                .Select(value => value.RecordId).ToHashSet(StringComparer.Ordinal);
            var trainPairs = validation.Pairwise.Where(value =>
                trainIds.Contains(value.FirstRecordId) &&
                trainIds.Contains(value.SecondRecordId)).ToArray();
            var validationPairs = validation.Pairwise.Where(value =>
                validationIds.Contains(value.FirstRecordId) &&
                validationIds.Contains(value.SecondRecordId)).ToArray();
            var trainBoundary = validation.Boundary.Where(value =>
                trainIds.Contains(value.RecordId)).ToArray();
            var validationBoundary = validation.Boundary.Where(value =>
                validationIds.Contains(value.RecordId)).ToArray();

            var weights = FitWeights(trainPairs, vectors);
            var scores = vectors.ToDictionary(pair => pair.Key,
                pair => Score(pair.Value, weights), StringComparer.Ordinal);
            var threshold = FitThreshold(trainBoundary, scores);
            var pairAccuracy = Accuracy(validationPairs, scores);
            var boundaryAccuracy = BoundaryAccuracy(
                validationBoundary, scores, threshold);
            var boardCorrelation = AbsoluteCorrelationBasisPoints(
                records.Where(value => scores.ContainsKey(value.RecordId))
                    .Select(value => (double)value.BoardSize).ToArray(),
                records.Where(value => scores.ContainsKey(value.RecordId))
                    .Select(value => (double)scores[value.RecordId]).ToArray());
            var thresholdSpread = LeaveOneSizeThresholdSpread(
                records, validation.Boundary, scores);
            var r5Share = RatioBasisPoints(
                scores.Values.Count(value => value >= threshold), scores.Count);
            var correlations = BuildCorrelations(records, vectors);

            Gate(gates, "validation-pair-count",
                validationPairs.Length >= policy.MinimumValidationComparisons,
                $"{validationPairs.Length}/{policy.MinimumValidationComparisons} validation comparisons");
            Gate(gates, "validation-pairwise-accuracy",
                pairAccuracy >= policy.MinimumValidationAccuracyBasisPoints,
                $"{pairAccuracy}/{policy.MinimumValidationAccuracyBasisPoints} bp");
            Gate(gates, "validation-boundary-evidence",
                validationBoundary.Length > 0 && boundaryAccuracy >=
                policy.MinimumValidationAccuracyBasisPoints,
                $"{boundaryAccuracy}/{policy.MinimumValidationAccuracyBasisPoints} bp; {validationBoundary.Length} labels");
            Gate(gates, "board-size-correlation",
                boardCorrelation <= policy.MaximumAbsoluteBoardSizeCorrelationBasisPoints,
                $"{boardCorrelation}/{policy.MaximumAbsoluteBoardSizeCorrelationBasisPoints} absolute bp");
            Gate(gates, "leave-one-size-threshold-stability",
                thresholdSpread <= policy.MaximumLeaveOneSizeThresholdSpread,
                $"{thresholdSpread}/{policy.MaximumLeaveOneSizeThresholdSpread} bp spread");
            Gate(gates, "upper-tier-share",
                r5Share >= policy.MinimumR5ShareBasisPoints &&
                r5Share <= policy.MaximumR5ShareBasisPoints,
                $"{r5Share} bp; allowed {policy.MinimumR5ShareBasisPoints}..{policy.MaximumR5ShareBasisPoints}");
            if (gates.Any(value => !value.Passed))
                return new DifficultyV3CalibrationResult(
                    DifficultyV3CalibrationStatus.Uncalibrated,
                    datasetId, null, gates, correlations, pairAccuracy,
                    boundaryAccuracy, boardCorrelation, thresholdSpread,
                    r5Share, errors);

            var playerLabels = validation.Boundary.Count(value =>
                value.Source == CalibrationLabelSource.Player);
            var status = playerLabels >= policy.MinimumPlayerBoundaryLabels
                ? DifficultyV3CalibrationStatus.PlayerValidated
                : DifficultyV3CalibrationStatus.ProvisionalDesigner;
            var profile = new DifficultyV3CalibrationProfile(
                "difficulty-v3-candidate-1", status, threshold,
                weights.Select((weight, index) =>
                    new DifficultyV3MetricWeight(
                        (DifficultyV3Feature)index, weight)).ToArray(),
                DifficultyV3Normalizer.CandidateNormalizationVersion,
                datasetId, calibrationDateUtc,
                DifficultyObservabilityRecord.CurrentSchemaVersion,
                records.Min(value => value.BoardSize),
                records.Max(value => value.BoardSize), policy.ApprovalId);
            return new DifficultyV3CalibrationResult(
                status, datasetId, profile, gates, correlations,
                pairAccuracy, boundaryAccuracy, boardCorrelation,
                thresholdSpread, r5Share, errors);
        }

        public static string BuildDatasetId(
            IEnumerable<DifficultyObservabilityRecord> records)
        {
            var canonical = string.Join("\n", (records ??
                    Array.Empty<DifficultyObservabilityRecord>())
                .Where(value => value != null)
                .OrderBy(value => value.CanonicalLevelSignature,
                    StringComparer.Ordinal)
                .ThenBy(value => value.RecordId, StringComparer.Ordinal)
                .Select(value => string.Join("|", value.RecordId,
                    value.CanonicalLevelSignature, value.BoardSize,
                    value.Strategy, value.DifficultyProfileVersion,
                    value.MetricsSchemaVersion)));
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(canonical));
            return "v3cal-" + string.Concat(hash.Take(12)
                .Select(value => value.ToString("x2", CultureInfo.InvariantCulture)));
        }

        public static bool IsValidationSignature(string signature) =>
            PositiveHash(signature) % ValidationModulo == 0;

        public static IReadOnlyList<CalibrationCorrelation> BuildCorrelations(
            IReadOnlyList<DifficultyObservabilityRecord> records,
            IReadOnlyDictionary<string, DifficultyV3NormalizedVector> vectors)
        {
            var result = new List<CalibrationCorrelation>();
            var usable = (records ?? Array.Empty<DifficultyObservabilityRecord>())
                .Where(value => value != null &&
                                vectors.ContainsKey(value.RecordId))
                .OrderBy(value => value.CanonicalLevelSignature,
                    StringComparer.Ordinal)
                .ThenBy(value => value.RecordId, StringComparer.Ordinal)
                .ToArray();
            var ordered = Enum.GetValues(typeof(DifficultyV3Feature))
                .Cast<DifficultyV3Feature>().ToArray();
            for (var first = 0; first < ordered.Length; first++)
            for (var second = first + 1; second < ordered.Length; second++)
            {
                var correlation = AbsoluteCorrelationBasisPoints(
                    usable.Select(value => (double)vectors[value.RecordId][ordered[first]]).ToArray(),
                    usable.Select(value => (double)vectors[value.RecordId][ordered[second]]).ToArray());
                result.Add(new CalibrationCorrelation(
                    ordered[first].ToString(), ordered[second].ToString(),
                    correlation, correlation >= 9000));
            }

            AddRawCorrelation(result, usable,
                "SuccessfulAssumptionCount", "SuccessfulContradictionCount",
                value => value.Observability?.PlayerMetrics
                    ?.SuccessfulMainlineAssumptionCount,
                value => value.Observability?.PlayerMetrics
                    ?.SuccessfulContradictionCount);
            AddRawCorrelation(result, usable,
                "AttemptedAssumptionCount", "ExploredBranchCount",
                value => value.Observability?.SearchMetrics
                    ?.AttemptedAssumptionCount,
                value => value.Observability?.SearchMetrics
                    ?.ExploredBranchCount);
            return result;
        }

        private static void AddRawCorrelation(
            ICollection<CalibrationCorrelation> result,
            IEnumerable<DifficultyObservabilityRecord> records,
            string firstName,
            string secondName,
            Func<DifficultyObservabilityRecord, int?> firstSelector,
            Func<DifficultyObservabilityRecord, int?> secondSelector)
        {
            var pairs = records.Select(value => new
                {
                    First = firstSelector(value),
                    Second = secondSelector(value)
                })
                .Where(value => value.First.HasValue && value.Second.HasValue)
                .ToArray();
            var correlation = AbsoluteCorrelationBasisPoints(
                pairs.Select(value => (double)value.First.Value).ToArray(),
                pairs.Select(value => (double)value.Second.Value).ToArray());
            result.Add(new CalibrationCorrelation(
                firstName, secondName, correlation, correlation >= 9000));
        }

        private static DifficultyV3CalibrationResult Uncalibrated(
            string datasetId,
            IEnumerable<CalibrationGateResult> gates,
            IEnumerable<string> errors,
            IReadOnlyList<DifficultyObservabilityRecord> records) =>
            new(DifficultyV3CalibrationStatus.Uncalibrated,
                datasetId, null, gates, Array.Empty<CalibrationCorrelation>(),
                0, 0, 0, 0, 0, errors);

        private static void Gate(
            ICollection<CalibrationGateResult> gates,
            string name, bool passed, string detail) =>
            gates.Add(new CalibrationGateResult(name, passed, detail));

        private static int[] FitWeights(
            IReadOnlyList<PairwiseDifficultyLabel> pairs,
            IReadOnlyDictionary<string, DifficultyV3NormalizedVector> vectors)
        {
            var best = new[] { 2000, 2000, 2000, 2000, 2000 };
            var bestAccuracy = Accuracy(pairs, vectors.ToDictionary(
                value => value.Key, value => Score(value.Value, best),
                StringComparer.Ordinal));
            const int step = 2500;
            for (var a = 0; a <= 10000; a += step)
            for (var b = 0; b <= 10000 - a; b += step)
            for (var c = 0; c <= 10000 - a - b; c += step)
            for (var d = 0; d <= 10000 - a - b - c; d += step)
            {
                var candidate = new[] { a, b, c, d, 10000 - a - b - c - d };
                var scores = vectors.ToDictionary(value => value.Key,
                    value => Score(value.Value, candidate), StringComparer.Ordinal);
                var accuracy = Accuracy(pairs, scores);
                if (accuracy > bestAccuracy ||
                    accuracy == bestAccuracy && LexicalLess(candidate, best))
                {
                    bestAccuracy = accuracy;
                    best = candidate;
                }
            }
            return best;
        }

        private static int FitThreshold(
            IReadOnlyList<DifficultyBoundaryLabel> labels,
            IReadOnlyDictionary<string, int> scores)
        {
            var candidates = labels.Where(value => scores.ContainsKey(value.RecordId))
                .Select(value => scores[value.RecordId])
                .Concat(new[] { 0, 10000 }).Distinct().OrderBy(value => value).ToArray();
            var best = 10000;
            var bestAccuracy = -1;
            foreach (var threshold in candidates)
            {
                var accuracy = BoundaryAccuracy(labels, scores, threshold);
                if (accuracy > bestAccuracy || accuracy == bestAccuracy && threshold < best)
                {
                    bestAccuracy = accuracy;
                    best = threshold;
                }
            }
            return best;
        }

        private static int Score(DifficultyV3NormalizedVector vector, int[] weights)
        {
            if (vector == null || weights == null || weights.Length != 5) return 0;
            long total = 0;
            for (var i = 0; i < weights.Length; i++)
                total += (long)vector[(DifficultyV3Feature)i] * weights[i];
            return (int)Math.Max(0, Math.Min(10000, (total + 5000) / 10000));
        }

        private static int Accuracy(
            IReadOnlyList<PairwiseDifficultyLabel> labels,
            IReadOnlyDictionary<string, int> scores)
        {
            var considered = 0;
            var correct = 0;
            foreach (var label in labels)
            {
                if (!scores.TryGetValue(label.FirstRecordId, out var first) ||
                    !scores.TryGetValue(label.SecondRecordId, out var second)) continue;
                considered++;
                var predicted = first == second ? string.Empty :
                    first > second ? label.FirstRecordId : label.SecondRecordId;
                if (predicted == label.HarderRecordId) correct++;
            }
            return RatioBasisPoints(correct, considered);
        }

        private static int BoundaryAccuracy(
            IReadOnlyList<DifficultyBoundaryLabel> labels,
            IReadOnlyDictionary<string, int> scores,
            int threshold)
        {
            var considered = 0;
            var correct = 0;
            foreach (var label in labels)
            {
                if (!scores.TryGetValue(label.RecordId, out var score)) continue;
                considered++;
                var predicted = score >= threshold
                    ? PerceivedDifficultyClass.PerceivedR5
                    : PerceivedDifficultyClass.PerceivedR4;
                if (predicted == label.DifficultyClass) correct++;
            }
            return RatioBasisPoints(correct, considered);
        }

        private static int LeaveOneSizeThresholdSpread(
            IReadOnlyList<DifficultyObservabilityRecord> records,
            IReadOnlyList<DifficultyBoundaryLabel> labels,
            IReadOnlyDictionary<string, int> scores)
        {
            var byId = records.ToDictionary(value => value.RecordId,
                StringComparer.Ordinal);
            var thresholds = records.Select(value => value.BoardSize).Distinct()
                .OrderBy(value => value).Select(size => FitThreshold(
                    labels.Where(value => byId.TryGetValue(value.RecordId, out var record) &&
                                          record.BoardSize != size).ToArray(), scores))
                .ToArray();
            return thresholds.Length < 2 ? 10000 : thresholds.Max() - thresholds.Min();
        }

        private static int AbsoluteCorrelationBasisPoints(double[] x, double[] y)
        {
            if (x.Length != y.Length || x.Length < 2) return 10000;
            var xMean = x.Average();
            var yMean = y.Average();
            double numerator = 0, xSquare = 0, ySquare = 0;
            for (var i = 0; i < x.Length; i++)
            {
                var xd = x[i] - xMean;
                var yd = y[i] - yMean;
                numerator += xd * yd;
                xSquare += xd * xd;
                ySquare += yd * yd;
            }
            if (xSquare <= 0 || ySquare <= 0) return 0;
            return (int)Math.Round(Math.Abs(numerator / Math.Sqrt(xSquare * ySquare)) * 10000,
                MidpointRounding.AwayFromZero);
        }

        private static int RatioBasisPoints(int numerator, int denominator) =>
            denominator <= 0 ? 0 : (int)Math.Round(
                numerator * 10000d / denominator,
                MidpointRounding.AwayFromZero);

        private static bool LexicalLess(int[] first, int[] second)
        {
            for (var i = 0; i < first.Length; i++)
            {
                if (first[i] == second[i]) continue;
                return first[i] < second[i];
            }
            return false;
        }

        private static int PositiveHash(string value)
        {
            unchecked
            {
                var hash = 2166136261u;
                foreach (var character in value ?? string.Empty)
                {
                    hash ^= character;
                    hash *= 16777619u;
                }
                return (int)(hash & 0x7fffffff);
            }
        }
    }
}
