using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public static class RegionTopology
    {
        public static bool AreAllRegionsConnected(int size, IReadOnlyList<int> regionIds, int expectedRegionCount)
        {
            if (size <= 0 || regionIds == null || regionIds.Count != size * size || expectedRegionCount <= 0)
                return false;

            var ids = new List<int>();
            for (var i = 0; i < regionIds.Count; i++)
            {
                var region = regionIds[i];
                if (region < 0) return false;
                if (!ids.Contains(region)) ids.Add(region);
            }
            if (ids.Count != expectedRegionCount) return false;

            for (var regionIndex = 0; regionIndex < ids.Count; regionIndex++)
            {
                var region = ids[regionIndex];
                var expectedCells = 0;
                for (var i = 0; i < regionIds.Count; i++) if (regionIds[i] == region) expectedCells++;
                if (CountConnectedCells(size, regionIds, region) != expectedCells)
                    return false;
            }

            return true;
        }

        private static int CountConnectedCells(int size, IReadOnlyList<int> regionIds, int region)
        {
            var first = -1;
            for (var i = 0; i < regionIds.Count; i++)
            {
                if (regionIds[i] == region) { first = i; break; }
            }

            if (first < 0) return 0;
            var visited = new bool[regionIds.Count];
            var queue = new Queue<int>();
            queue.Enqueue(first);
            visited[first] = true;
            var count = 0;

            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                count++;
                var row = cell / size;
                var col = cell % size;
                TryVisit(row - 1, col);
                TryVisit(row + 1, col);
                TryVisit(row, col - 1);
                TryVisit(row, col + 1);
            }

            return count;

            void TryVisit(int row, int col)
            {
                if (row < 0 || row >= size || col < 0 || col >= size) return;
                var next = row * size + col;
                if (visited[next] || regionIds[next] != region) return;
                visited[next] = true;
                queue.Enqueue(next);
            }
        }
    }
}
