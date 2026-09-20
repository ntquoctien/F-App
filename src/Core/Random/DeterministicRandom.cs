using System;

namespace Meowdoku.Generation
{
    public sealed class DeterministicRandom
    {
        private readonly Random random;

        public DeterministicRandom(int seed)
        {
            random = new Random(seed);
        }

        public int Next(int minInclusive, int maxExclusive)
        {
            return random.Next(minInclusive, maxExclusive);
        }

        public static int DeriveSeed(int baseSeed, int levelIndex)
        {
            unchecked
            {
                var value = baseSeed;
                value = (value * 397) ^ levelIndex;
                value ^= 0x5F356495;
                return value;
            }
        }
    }
}
