using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum ProductionDistributionMode { Fixed, Weighted }
    [Serializable]
    public sealed class ProductionWeight
    {
        public int value;
        public int percent;

        public ProductionWeight(int value, int percent)
        {
            this.value = value;
            this.percent = percent;
        }
    }


    public class PortablePlanSettings
    {
        public int StartLevelIndex = 1000;
        public int LevelCount = 50;
        public int BaseSeed = 987654321;
        public ProductionDistributionMode SizeMode = ProductionDistributionMode.Fixed;
        public int FixedBoardSize = 9;
        public readonly List<ProductionWeight> SizeWeights = new()
        {
            new ProductionWeight(6, 0), new ProductionWeight(7, 0),
            new ProductionWeight(8, 30),
            new ProductionWeight(9, 40), new ProductionWeight(10, 20),
            new ProductionWeight(11, 10), new ProductionWeight(12, 0)
        };
        public ProductionDistributionMode DifficultyMode = ProductionDistributionMode.Weighted;
        public DifficultyRank FixedDifficulty = DifficultyRank.R2;
        public readonly List<ProductionWeight> DifficultyWeights = new()
        {
            new ProductionWeight((int)DifficultyRank.R1, 30),
            new ProductionWeight((int)DifficultyRank.R2, 40),
            new ProductionWeight((int)DifficultyRank.R3, 20),
            new ProductionWeight((int)DifficultyRank.R4, 10)
        };

    }

    public sealed class PortablePlanRow
    {
        public int Ordinal { get; }
        public int LevelIndex { get; }
        public int BoardSize { get; }
        public DifficultyRank TargetDifficulty { get; }
        public int Seed { get; }
        public PortablePlanRow(int ordinal, int index, int size, DifficultyRank tier, int seed)
        { Ordinal = ordinal; LevelIndex = index; BoardSize = size; TargetDifficulty = tier; Seed = seed; }
    }

    // Extracted from ProductionGenerationPlanBuilder; order, rounding and salts are unchanged.
    public static class PortableProductionPlanner
    {
        public static IReadOnlyList<PortablePlanRow> Build(PortablePlanSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (settings.StartLevelIndex < 1 || settings.LevelCount < 1 || settings.LevelCount > 10000 ||
                ValidateDistribution(settings).Count > 0)
                throw new ArgumentException("Invalid production distribution.", nameof(settings));
            var sizes = settings.SizeMode == ProductionDistributionMode.Fixed
                ? Enumerable.Repeat(settings.FixedBoardSize, settings.LevelCount).ToList()
                : AllocateAndShuffle(settings.SizeWeights, settings.LevelCount,
                    DeterministicRandom.DeriveSeed(settings.BaseSeed, 701));
            var tiers = settings.DifficultyMode == ProductionDistributionMode.Fixed
                ? Enumerable.Repeat((int)settings.FixedDifficulty, settings.LevelCount).ToList()
                : AllocateAndShuffle(settings.DifficultyWeights, settings.LevelCount,
                    DeterministicRandom.DeriveSeed(settings.BaseSeed, 1709));


            var rows = new List<PortablePlanRow>(settings.LevelCount);
            for (var i = 0; i < settings.LevelCount; i++)
            {
                var index = settings.StartLevelIndex + i;
                rows.Add(new PortablePlanRow(i, index, sizes[i], (DifficultyRank)tiers[i],
                    DeterministicRandom.DeriveSeed(settings.BaseSeed, index)));
            }
            return rows;
        }

        public static List<string> ValidateDistribution(PortablePlanSettings settings)
        {
            var errors = new List<string>();
            if (settings.SizeMode == ProductionDistributionMode.Fixed &&
                (settings.FixedBoardSize < 6 || settings.FixedBoardSize > 12))
                errors.Add("Kích thước cố định phải từ 6×6 đến 12×12.");
            if (settings.DifficultyMode == ProductionDistributionMode.Fixed &&
                (settings.FixedDifficulty < DifficultyRank.R1 ||
                 settings.FixedDifficulty > DifficultyRank.R4))
                errors.Add("Generator chỉ hỗ trợ R1-R4.");
            ValidateWeights(settings.SizeWeights, 6, 12, "kích thước", errors,
                settings.SizeMode == ProductionDistributionMode.Weighted);
            ValidateWeights(settings.DifficultyWeights, 1, 4, "độ khó", errors,
                settings.DifficultyMode == ProductionDistributionMode.Weighted);
            return errors;
        }

        public static IReadOnlyDictionary<int, int> AllocateQuotas(
            IReadOnlyList<ProductionWeight> weights, int count)
        {
            var result = weights.ToDictionary(x => x.value, _ => 0);
            var remainders = new List<(int value, int remainder, int order)>();
            var assigned = 0;
            for (var i = 0; i < weights.Count; i++)
            {
                var scaled = weights[i].percent * count;
                var quota = scaled / 100;
                result[weights[i].value] = quota;
                assigned += quota;
                remainders.Add((weights[i].value, scaled % 100, i));
            }
            foreach (var entry in remainders.OrderByDescending(x => x.remainder)
                         .ThenBy(x => x.order).Take(count - assigned))
                result[entry.value]++;
            return result;
        }

        private static List<int> AllocateAndShuffle(
            IReadOnlyList<ProductionWeight> weights, int count, int seed)
        {
            var quotas = AllocateQuotas(weights, count);
            var values = new List<int>(count);
            foreach (var item in weights)
                for (var i = 0; i < quotas[item.value]; i++) values.Add(item.value);
            var random = new DeterministicRandom(seed);
            for (var i = values.Count - 1; i > 0; i--)
            {
                var other = random.Next(0, i + 1);
                (values[i], values[other]) = (values[other], values[i]);
            }
            return values;
        }

        private static void ValidateWeights(IReadOnlyList<ProductionWeight> weights,
            int minimum, int maximum, string label, ICollection<string> errors,
            bool required)
        {
            if (!required) return;
            if (weights == null || weights.Count != maximum - minimum + 1 ||
                weights.Select(x => x.value).Distinct().Count() != weights.Count ||
                weights.Any(x => x.value < minimum || x.value > maximum || x.percent < 0))
            {
                errors.Add($"Bảng tỷ lệ {label} không hợp lệ.");
                return;
            }
            var total = weights.Sum(x => x.percent);
            if (total != 100) errors.Add($"Tổng tỷ lệ {label} phải đúng 100% (hiện tại {total}%).");
        }
    }
}
