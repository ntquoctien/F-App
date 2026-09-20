using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public static class BoundaryMutator
    {
        public static bool TryMutate(
            int size,
            IReadOnlyList<int> sourceRegions,
            IReadOnlyList<CellPosition> seedCats,
            int seed,
            out int[] mutated)
        {
            mutated = null;
            if (size <= 0 || sourceRegions == null || sourceRegions.Count != size * size || seedCats == null)
                return false;

            var protectedCells = new bool[size * size];
            for (var i = 0; i < seedCats.Count; i++)
            {
                var cat = seedCats[i];
                if (cat.Row >= 0 && cat.Row < size && cat.Col >= 0 && cat.Col < size)
                    protectedCells[cat.Row * size + cat.Col] = true;
            }

            var candidates = new List<int>();
            for (var cell = 0; cell < sourceRegions.Count; cell++)
            {
                if (protectedCells[cell]) continue;
                var row = cell / size; var col = cell % size; var current = sourceRegions[cell];
                if ((row > 0 && sourceRegions[cell - size] != current) ||
                    (row + 1 < size && sourceRegions[cell + size] != current) ||
                    (col > 0 && sourceRegions[cell - 1] != current) ||
                    (col + 1 < size && sourceRegions[cell + 1] != current))
                    candidates.Add(cell);
            }

            var random = new DeterministicRandom(seed);
            while (candidates.Count > 0)
            {
                var choiceIndex = random.Next(0, candidates.Count);
                var cell = candidates[choiceIndex];
                candidates.RemoveAt(choiceIndex);
                var targets = NeighborRegions(size, sourceRegions, cell);
                for (var i = 0; i < targets.Count; i++)
                {
                    var copy = new int[sourceRegions.Count];
                    for (var j = 0; j < copy.Length; j++) copy[j] = sourceRegions[j];
                    copy[cell] = targets[i];
                    if (!RegionTopology.AreAllRegionsConnected(size, copy, size)) continue;
                    mutated = copy;
                    return true;
                }
            }
            return false;
        }

        private static List<int> NeighborRegions(int size, IReadOnlyList<int> regions, int cell)
        {
            var result = new List<int>();
            var row = cell / size; var col = cell % size; var current = regions[cell];
            Add(row - 1, col); Add(row + 1, col); Add(row, col - 1); Add(row, col + 1);
            return result;
            void Add(int r, int c)
            {
                if (r < 0 || r >= size || c < 0 || c >= size) return;
                var id = regions[r * size + c];
                if (id != current && !result.Contains(id)) result.Add(id);
            }
        }
    }
}
