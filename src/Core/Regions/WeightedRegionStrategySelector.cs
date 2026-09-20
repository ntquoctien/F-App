using System;
using System.Collections.Generic;

namespace Meowdoku.Generation
{
    [Serializable]
    public sealed class RegionStrategyWeight
    {
        public RegionStrategy strategy;
        public int weight;

        public RegionStrategyWeight(RegionStrategy strategy, int weight)
        {
            this.strategy = strategy;
            this.weight = weight;
        }
    }

    public static class WeightedRegionStrategySelector
    {
        public static bool TrySelect(
            IReadOnlyList<RegionStrategyWeight> weights,
            DeterministicRandom random,
            out RegionStrategy strategy)
        {
            strategy = RegionStrategy.Balanced;
            if (weights == null || random == null) return false;
            var total = 0;
            for (var i = 0; i < weights.Count; i++)
                if (weights[i] != null && weights[i].weight > 0) total += weights[i].weight;
            if (total <= 0) return false;

            var roll = random.Next(0, total);
            for (var i = 0; i < weights.Count; i++)
            {
                var entry = weights[i];
                if (entry == null || entry.weight <= 0) continue;
                if (roll < entry.weight) { strategy = entry.strategy; return true; }
                roll -= entry.weight;
            }
            return false;
        }
    }
}
