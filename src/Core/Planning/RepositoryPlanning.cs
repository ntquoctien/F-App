using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum DifficultyTag
    {
        SuperEasy,
        Easy,
        Medium,
        Hard,
        SuperHard
    }

    public static class DifficultyTagMapping
    {
        public static DifficultyRank ToRank(DifficultyTag tag) =>
            LevelDifficultyScale.FromTag(tag);

        public static DifficultyTag FromRank(DifficultyRank rank) =>
            LevelDifficultyScale.ToTag(rank);
    }

    [Serializable]
    public sealed class DifficultyCyclePattern
    {
        public List<DifficultyTag> entries = CreateDefaultEntries();

        public int Count => entries?.Count ?? 0;

        public DifficultyTag Resolve(int levelIndex)
        {
            if (levelIndex <= 0)
                throw new ArgumentOutOfRangeException(
                    nameof(levelIndex), "Level index must be positive.");
            if (entries == null || entries.Count == 0)
                throw new InvalidOperationException("Difficulty cycle is empty.");
            return entries[(levelIndex - 1) % entries.Count];
        }

        public Dictionary<DifficultyTag, int> CountDemand(
            int startLevel,
            int endLevel)
        {
            if (startLevel <= 0 || endLevel < startLevel)
                throw new ArgumentOutOfRangeException(
                    nameof(startLevel), "Level interval is invalid.");
            var result = CreateZeroTagCounts();
            for (var level = startLevel; level <= endLevel; level++)
                result[Resolve(level)]++;
            return result;
        }

        public bool IsValid =>
            entries != null &&
            entries.Count > 0 &&
            entries.All(tag => Enum.IsDefined(typeof(DifficultyTag), tag));

        public void ResetDefault() => entries = CreateDefaultEntries();

        public static DifficultyCyclePattern CreateDefault() =>
            new() { entries = CreateDefaultEntries() };

        private static List<DifficultyTag> CreateDefaultEntries() => new()
        {
            DifficultyTag.Easy,
            DifficultyTag.Medium,
            DifficultyTag.Easy,
            DifficultyTag.Medium,
            DifficultyTag.Hard,
            DifficultyTag.SuperEasy,
            DifficultyTag.Easy,
            DifficultyTag.Medium,
            DifficultyTag.Hard,
            DifficultyTag.SuperHard
        };

        internal static Dictionary<DifficultyTag, int> CreateZeroTagCounts()
        {
            var result = new Dictionary<DifficultyTag, int>();
            foreach (DifficultyTag tag in Enum.GetValues(typeof(DifficultyTag)))
                result[tag] = 0;
            return result;
        }
    }

    [Serializable]
    public sealed class RepositoryMapRecord
    {
        public string mapId;
        public string assetPath;
        public int boardSize;
        public DifficultyTag difficultyTag;
        public string duplicateSignature;
        public bool valid = true;

        public RepositoryMapRecord(
            string mapId,
            string assetPath,
            int boardSize,
            DifficultyTag difficultyTag,
            string duplicateSignature,
            bool valid = true)
        {
            this.mapId = mapId ?? string.Empty;
            this.assetPath = assetPath ?? string.Empty;
            this.boardSize = boardSize;
            this.difficultyTag = difficultyTag;
            this.duplicateSignature = duplicateSignature ?? string.Empty;
            this.valid = valid;
        }
    }

    public enum RepositorySelectionPolicy
    {
        UnusedFirst,
        LeastRecentlyUsed,
        Sequential,
        SeededDeterministic
    }

    public readonly struct RepositoryDemandStatus
    {
        public DifficultyTag Tag { get; }
        public int Required { get; }
        public int Available { get; }
        public int Missing => Math.Max(0, Required - Available);

        public RepositoryDemandStatus(
            DifficultyTag tag,
            int required,
            int available)
        {
            Tag = tag;
            Required = required;
            Available = available;
        }
    }

    public readonly struct ProgressionAssignment
    {
        public int LevelIndex { get; }
        public int PatternPosition { get; }
        public DifficultyTag RequiredTag { get; }
        public RepositoryMapRecord Map { get; }

        public ProgressionAssignment(
            int levelIndex,
            int patternPosition,
            DifficultyTag requiredTag,
            RepositoryMapRecord map)
        {
            LevelIndex = levelIndex;
            PatternPosition = patternPosition;
            RequiredTag = requiredTag;
            Map = map;
        }
    }

    public sealed class ProgressionScheduleResult
    {
        public IReadOnlyList<ProgressionAssignment> Assignments { get; }
        public IReadOnlyList<RepositoryDemandStatus> Demand { get; }
        public bool Success { get; }
        public string Error { get; }

        public ProgressionScheduleResult(
            IReadOnlyList<ProgressionAssignment> assignments,
            IReadOnlyList<RepositoryDemandStatus> demand,
            bool success,
            string error)
        {
            Assignments = assignments ?? Array.Empty<ProgressionAssignment>();
            Demand = demand ?? Array.Empty<RepositoryDemandStatus>();
            Success = success;
            Error = error ?? string.Empty;
        }
    }

    public static class RepositoryScheduler
    {
        public static IReadOnlyList<RepositoryDemandStatus> CalculateDemand(
            DifficultyCyclePattern pattern,
            IReadOnlyList<RepositoryMapRecord> repository,
            int startLevel,
            int endLevel)
        {
            if (pattern == null || !pattern.IsValid)
                throw new ArgumentException(
                    "A valid difficulty cycle is required.", nameof(pattern));
            var required = pattern.CountDemand(startLevel, endLevel);
            var available = DifficultyCyclePattern.CreateZeroTagCounts();
            if (repository != null)
            {
                var distinctIds = new HashSet<string>();
                for (var i = 0; i < repository.Count; i++)
                {
                    var map = repository[i];
                    if (map == null || !map.valid || !distinctIds.Add(map.mapId))
                        continue;
                    available[map.difficultyTag]++;
                }
            }

            var result = new List<RepositoryDemandStatus>();
            foreach (DifficultyTag tag in Enum.GetValues(typeof(DifficultyTag)))
                result.Add(new RepositoryDemandStatus(
                    tag, required[tag], available[tag]));
            return result;
        }

        public static ProgressionScheduleResult Build(
            DifficultyCyclePattern pattern,
            IReadOnlyList<RepositoryMapRecord> repository,
            int startLevel,
            int endLevel,
            RepositorySelectionPolicy policy,
            int selectionSeed,
            bool allowReuse)
        {
            if (pattern == null || !pattern.IsValid)
                return new ProgressionScheduleResult(
                    null, null, false, "Difficulty cycle is invalid.");
            if (startLevel <= 0 || endLevel < startLevel)
                return new ProgressionScheduleResult(
                    null, null, false, "Level interval is invalid.");

            var maps = repository?
                .Where(map => map != null && map.valid)
                .GroupBy(map => map.mapId)
                .Select(group => group.First())
                .OrderBy(map => map.mapId, StringComparer.Ordinal)
                .ToList() ?? new List<RepositoryMapRecord>();
            var demand = CalculateDemand(
                pattern, maps, startLevel, endLevel);
            if (!allowReuse)
            {
                var missing = demand.Where(item => item.Missing > 0).ToArray();
                if (missing.Length > 0)
                    return new ProgressionScheduleResult(
                        null,
                        demand,
                        false,
                        string.Join(
                            "\n",
                            missing.Select(item =>
                                $"Not enough {item.Tag} maps: required " +
                                $"{item.Required}, available {item.Available}, " +
                                $"missing {item.Missing}.")));
            }

            var useCounts = new Dictionary<string, int>();
            var lastUsed = new Dictionary<string, int>();
            var assignments = new List<ProgressionAssignment>();
            var previousSize = -1;
            var previousSignature = string.Empty;
            for (var level = startLevel; level <= endLevel; level++)
            {
                var tag = pattern.Resolve(level);
                var candidates = maps
                    .Where(map => map.difficultyTag == tag)
                    .Where(map => allowReuse ||
                                  !useCounts.ContainsKey(map.mapId))
                    .ToList();
                if (candidates.Count == 0)
                    return new ProgressionScheduleResult(
                        assignments,
                        demand,
                        false,
                        $"No {tag} map is available for level {level}.");

                var diverse = candidates.Where(map =>
                    map.boardSize != previousSize &&
                    (string.IsNullOrEmpty(previousSignature) ||
                     map.duplicateSignature != previousSignature)).ToList();
                if (diverse.Count > 0) candidates = diverse;

                var chosen = Select(
                    candidates,
                    policy,
                    selectionSeed,
                    level,
                    useCounts,
                    lastUsed);
                assignments.Add(new ProgressionAssignment(
                    level,
                    (level - 1) % pattern.Count + 1,
                    tag,
                    chosen));
                useCounts[chosen.mapId] =
                    useCounts.TryGetValue(chosen.mapId, out var used)
                        ? used + 1
                        : 1;
                lastUsed[chosen.mapId] = level;
                previousSize = chosen.boardSize;
                previousSignature = chosen.duplicateSignature;
            }

            return new ProgressionScheduleResult(
                assignments, demand, true, string.Empty);
        }

        private static RepositoryMapRecord Select(
            List<RepositoryMapRecord> candidates,
            RepositorySelectionPolicy policy,
            int selectionSeed,
            int level,
            IReadOnlyDictionary<string, int> useCounts,
            IReadOnlyDictionary<string, int> lastUsed)
        {
            candidates.Sort((left, right) =>
                string.CompareOrdinal(left.mapId, right.mapId));
            switch (policy)
            {
                case RepositorySelectionPolicy.LeastRecentlyUsed:
                    return candidates
                        .OrderBy(map => lastUsed.TryGetValue(
                            map.mapId, out var usedAt)
                            ? usedAt
                            : int.MinValue)
                        .ThenBy(map => map.mapId, StringComparer.Ordinal)
                        .First();
                case RepositorySelectionPolicy.SeededDeterministic:
                {
                    var minimumUse = candidates.Min(map =>
                        useCounts.TryGetValue(map.mapId, out var used)
                            ? used
                            : 0);
                    var leastUsed = candidates.Where(map =>
                        (useCounts.TryGetValue(map.mapId, out var used)
                            ? used
                            : 0) == minimumUse).ToList();
                    var random = new DeterministicRandom(
                        DeterministicRandom.DeriveSeed(
                            selectionSeed, level ^ 0x53434844));
                    return leastUsed[random.Next(0, leastUsed.Count)];
                }
                case RepositorySelectionPolicy.UnusedFirst:
                    return candidates
                        .OrderBy(map => useCounts.TryGetValue(
                            map.mapId, out var used)
                            ? used
                            : 0)
                        .ThenBy(map => map.mapId, StringComparer.Ordinal)
                        .First();
                default:
                    return candidates[0];
            }
        }
    }
}
