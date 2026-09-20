using System;
using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public static class GenerationBoardSizeLimits
    {
        // Core only requires a positive square size. Editor profiles decide
        // the practical range (the default repository profile uses 4..12).
        public const int Minimum = 1;
        public const int Maximum = int.MaxValue;
    }

    [Serializable]
    public sealed class BoardSizeWeight
    {
        public int boardSize;
        public int weight;

        public BoardSizeWeight(int boardSize, int weight)
        {
            this.boardSize = boardSize;
            this.weight = weight;
        }
    }

    [Serializable]
    public sealed class LevelPlanEntry
    {
        public int boardSize;
        public DifficultyRank difficultyRank;
        // Deprecated legacy label. Production technical identity is derived
        // exclusively from LevelIndex and never reads this field.
        public string outputName;

        public LevelPlanEntry(int boardSize, DifficultyRank difficultyRank, string outputName = null)
        {
            this.boardSize = boardSize;
            this.difficultyRank = difficultyRank;
            this.outputName = outputName ?? string.Empty;
        }
    }

    [Serializable]
    public sealed class LevelPlanRange
    {
        public int firstIndex;
        public int lastIndex;
        public LevelPlanEntry entry;

        public bool Contains(int index) => index >= firstIndex && index <= lastIndex;
    }

    [Serializable]
    public sealed class LevelPlanPattern
    {
        public int startIndex;
        public List<LevelPlanEntry> entries = new();

        public bool TryResolve(int index, out LevelPlanEntry entry)
        {
            entry = null;
            if (entries == null || entries.Count == 0 || index < startIndex) return false;
            entry = entries[(index - startIndex) % entries.Count];
            return entry != null;
        }
    }

    [Serializable]
    public sealed class BoardSizeRangeRule
    {
        public int firstIndex;
        public int lastIndex;
        public int boardSize;

        public bool Contains(int index) => index >= firstIndex && index <= lastIndex;
    }

    public readonly struct ResolvedPlanLevel
    {
        public int LevelIndex { get; }
        public DifficultyRank TargetDifficulty { get; }
        public int BoardSize { get; }
        public int BoardSizeSeed { get; }

        public ResolvedPlanLevel(
            int levelIndex,
            DifficultyRank targetDifficulty,
            int boardSize,
            int boardSizeSeed)
        {
            LevelIndex = levelIndex;
            TargetDifficulty = targetDifficulty;
            BoardSize = boardSize;
            BoardSizeSeed = boardSizeSeed;
        }
    }

    public sealed class GenerationPlanValidationResult
    {
        private readonly List<string> errors = new();
        public IReadOnlyList<string> Errors => errors;
        public bool IsValid => errors.Count == 0;
        public void Add(string message) => errors.Add(message);
    }

    [Serializable]
    public sealed class GenerationPlan
    {
        public LevelPlanEntry defaultEntry = new(4, DifficultyRank.R1);
        public List<LevelPlanPattern> patterns = new();
        public List<LevelPlanRange> ranges = new();
        public List<LevelPlanRange> overrides = new();
        public List<BoardSizeRangeRule> boardSizeRanges = new();
        public List<BoardSizeRangeRule> boardSizeOverrides = new();
        public int fixedBoardSize;
        public bool useWeightedRandomBoardSize;
        public List<BoardSizeWeight> boardSizeWeights = new()
        {
            new BoardSizeWeight(4, 20),
            new BoardSizeWeight(5, 20),
            new BoardSizeWeight(6, 20),
            new BoardSizeWeight(7, 20),
            new BoardSizeWeight(8, 20)
        };

        public LevelPlanEntry Resolve(int levelIndex)
        {
            var match = FindLastContaining(overrides, levelIndex);
            if (match != null) return match.entry;
            match = FindLastContaining(ranges, levelIndex);
            if (match != null) return match.entry;
            for (var i = patterns.Count - 1; i >= 0; i--)
            {
                if (patterns[i] != null && patterns[i].TryResolve(levelIndex, out var entry)) return entry;
            }
            return defaultEntry;
        }

        public int ResolveBoardSize(int levelIndex, int baseSeed)
        {
            var explicitRule = FindLastContaining(boardSizeOverrides, levelIndex) ??
                               FindLastContaining(boardSizeRanges, levelIndex);
            if (explicitRule != null) return explicitRule.boardSize;
            if (fixedBoardSize > 0) return fixedBoardSize;

            var defaultSize = defaultEntry?.boardSize ?? 0;
            if (!useWeightedRandomBoardSize || boardSizeWeights == null) return defaultSize;

            var totalWeight = 0;
            for (var i = 0; i < boardSizeWeights.Count; i++)
            {
                var item = boardSizeWeights[i];
                if (item == null || item.weight <= 0) continue;
                if (totalWeight > int.MaxValue - item.weight) return defaultSize;
                totalWeight += item.weight;
            }
            if (totalWeight <= 0) return defaultSize;

            var random = new DeterministicRandom(ResolveBoardSizeSeed(levelIndex, baseSeed));
            var value = random.Next(0, totalWeight);
            for (var i = 0; i < boardSizeWeights.Count; i++)
            {
                var item = boardSizeWeights[i];
                if (item == null || item.weight <= 0) continue;
                if (value < item.weight) return item.boardSize;
                value -= item.weight;
            }
            return defaultSize;
        }

        public DifficultyRank ResolveDifficulty(int levelIndex) =>
            Resolve(levelIndex)?.difficultyRank ?? defaultEntry?.difficultyRank ?? DifficultyRank.R1;

        public int ResolveBoardSizeSeed(int levelIndex, int baseSeed) =>
            DeterministicRandom.DeriveSeed(baseSeed, levelIndex ^ 0x4253495A);

        public ResolvedPlanLevel ResolveLevel(int levelIndex, int baseSeed) =>
            new(
                levelIndex,
                ResolveDifficulty(levelIndex),
                ResolveBoardSize(levelIndex, baseSeed),
                ResolveBoardSizeSeed(levelIndex, baseSeed));

        public GenerationPlanValidationResult Validate(
            int minimumBoardSize = GenerationBoardSizeLimits.Minimum,
            int maximumBoardSize = GenerationBoardSizeLimits.Maximum)
        {
            var result = new GenerationPlanValidationResult();
            if (minimumBoardSize <= 0 || maximumBoardSize < minimumBoardSize)
            {
                result.Add("Board-size validation range is invalid.");
                return result;
            }
            ValidateDefaultEntry(
                defaultEntry, minimumBoardSize, maximumBoardSize, result);
            ValidateDifficultyRanges(ranges, "range", result);
            ValidateDifficultyRanges(overrides, "override", result);
            ValidateBoardSizeRanges(
                boardSizeRanges, "board-size range",
                minimumBoardSize, maximumBoardSize, result);
            ValidateBoardSizeRanges(
                boardSizeOverrides, "board-size override",
                minimumBoardSize, maximumBoardSize, result);
            if (fixedBoardSize != 0 &&
                (fixedBoardSize < minimumBoardSize || fixedBoardSize > maximumBoardSize))
                result.Add(
                    $"Fixed board size must be in [{minimumBoardSize}, {maximumBoardSize}] or 0.");
            if (patterns != null) for (var i = 0; i < patterns.Count; i++)
            {
                var pattern = patterns[i];
                if (pattern == null || pattern.entries == null || pattern.entries.Count == 0) { result.Add($"Pattern {i} has no entries."); continue; }
                for (var j = 0; j < pattern.entries.Count; j++)
                    ValidateDifficultyEntry(
                        pattern.entries[j], $"pattern {i} entry {j}", result);
            }
            ValidateBoardSizeWeights(minimumBoardSize, maximumBoardSize, result);
            return result;
        }

        private void ValidateBoardSizeWeights(
            int minimumBoardSize,
            int maximumBoardSize,
            GenerationPlanValidationResult result)
        {
            if (!useWeightedRandomBoardSize) return;
            if (boardSizeWeights == null || boardSizeWeights.Count == 0)
            {
                result.Add("Weighted random board size is enabled but no weights are configured.");
                return;
            }

            var sizes = new HashSet<int>();
            long total = 0;
            for (var i = 0; i < boardSizeWeights.Count; i++)
            {
                var item = boardSizeWeights[i];
                if (item == null) { result.Add($"Board size weight {i} is null."); continue; }
                if (item.boardSize < minimumBoardSize || item.boardSize > maximumBoardSize)
                    result.Add($"Board size weight {i} must target a size in [{minimumBoardSize}, {maximumBoardSize}].");
                if (item.weight < 0) result.Add($"Board size weight {i} cannot be negative.");
                if (!sizes.Add(item.boardSize)) result.Add($"Board size {item.boardSize} is configured more than once.");
                if (item.weight > 0) total += item.weight;
            }
            if (total <= 0) result.Add("At least one board size weight must be positive.");
            if (total > int.MaxValue) result.Add("Total board size weight is too large.");
        }

        private static LevelPlanRange FindLastContaining(List<LevelPlanRange> rules, int index)
        {
            if (rules == null) return null;
            for (var i = rules.Count - 1; i >= 0; i--) if (rules[i] != null && rules[i].Contains(index)) return rules[i];
            return null;
        }

        private static BoardSizeRangeRule FindLastContaining(
            List<BoardSizeRangeRule> rules, int index)
        {
            if (rules == null) return null;
            for (var i = rules.Count - 1; i >= 0; i--)
                if (rules[i] != null && rules[i].Contains(index))
                    return rules[i];
            return null;
        }

        private static void ValidateDifficultyRanges(
            List<LevelPlanRange> rules,
            string name,
            GenerationPlanValidationResult result)
        {
            if (rules == null) return;
            for (var i = 0; i < rules.Count; i++)
            {
                var rule = rules[i];
                if (rule == null) { result.Add($"{name} {i} is null."); continue; }
                if (rule.firstIndex < 0 || rule.lastIndex < rule.firstIndex) result.Add($"{name} {i} has an invalid index interval.");
                ValidateDifficultyEntry(rule.entry, $"{name} {i}", result);
                for (var previous = 0; previous < i; previous++)
                {
                    var other = rules[previous];
                    if (other != null && rule.firstIndex <= other.lastIndex && other.firstIndex <= rule.lastIndex)
                        result.Add($"{name} {i} overlaps {name} {previous}.");
                }
            }
        }

        private static void ValidateBoardSizeRanges(
            List<BoardSizeRangeRule> rules,
            string name,
            int min,
            int max,
            GenerationPlanValidationResult result)
        {
            if (rules == null) return;
            for (var i = 0; i < rules.Count; i++)
            {
                var rule = rules[i];
                if (rule == null)
                {
                    result.Add($"{name} {i} is null.");
                    continue;
                }
                if (rule.firstIndex < 0 || rule.lastIndex < rule.firstIndex)
                    result.Add($"{name} {i} has an invalid index interval.");
                if (rule.boardSize < min || rule.boardSize > max)
                    result.Add($"{name} {i} board size must be in [{min}, {max}].");
                for (var previous = 0; previous < i; previous++)
                {
                    var other = rules[previous];
                    if (other != null &&
                        rule.firstIndex <= other.lastIndex &&
                        other.firstIndex <= rule.lastIndex)
                        result.Add($"{name} {i} overlaps {name} {previous}.");
                }
            }
        }

        private static void ValidateDefaultEntry(
            LevelPlanEntry entry,
            int min,
            int max,
            GenerationPlanValidationResult result)
        {
            if (entry == null)
            {
                result.Add("default entry is null.");
                return;
            }
            if (entry.boardSize < min || entry.boardSize > max)
                result.Add($"default board size must be in [{min}, {max}].");
            ValidateDifficultyEntry(entry, "default", result);
        }

        private static void ValidateDifficultyEntry(
            LevelPlanEntry entry,
            string name,
            GenerationPlanValidationResult result)
        {
            if (entry == null)
            {
                result.Add($"{name} entry is null.");
                return;
            }
            if (entry.difficultyRank < DifficultyRank.R1 ||
                entry.difficultyRank > DifficultyRank.R5)
                result.Add($"{name} has an invalid difficulty rank.");
        }
    }
}
