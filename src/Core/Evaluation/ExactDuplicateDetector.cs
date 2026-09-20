using System.Collections.Generic;
using System.Text;

namespace Meowdoku.Generation
{
    public static class ExactDuplicateDetector
    {
        public static string BuildCanonicalSignature(int size, IReadOnlyList<int> regionIds)
        {
            return BuildCanonicalSignatureInternal(size, regionIds, null);
        }

        public static string BuildCanonicalSignature(
            int size,
            IReadOnlyList<int> regionIds,
            IReadOnlyList<CellPosition> solutionCats)
        {
            if (solutionCats == null || solutionCats.Count != size) return string.Empty;
            return BuildCanonicalSignatureInternal(size, regionIds, solutionCats);
        }

        private static string BuildCanonicalSignatureInternal(
            int size,
            IReadOnlyList<int> regionIds,
            IReadOnlyList<CellPosition> solutionCats)
        {
            if (size <= 0 || regionIds == null || regionIds.Count != size * size) return string.Empty;
            HashSet<int> catCells = null;
            if (solutionCats != null)
            {
                catCells = new HashSet<int>();
                for (var i = 0; i < solutionCats.Count; i++)
                {
                    var cat = solutionCats[i];
                    if (cat.Row < 0 || cat.Row >= size || cat.Col < 0 || cat.Col >= size)
                        return string.Empty;
                    catCells.Add(cat.Row * size + cat.Col);
                }
                if (catCells.Count != solutionCats.Count) return string.Empty;
            }

            string best = null;
            for (var transform = 0; transform < 8; transform++)
            {
                var normalized = new Dictionary<int, int>();
                var nextId = 0;
                var builder = new StringBuilder(size * size * 3);
                for (var row = 0; row < size; row++)
                for (var col = 0; col < size; col++)
                {
                    Transform(size, row, col, transform, out var sourceRow, out var sourceCol);
                    var sourceId = regionIds[sourceRow * size + sourceCol];
                    if (!normalized.TryGetValue(sourceId, out var id))
                    {
                        id = nextId++;
                        normalized.Add(sourceId, id);
                    }
                    builder.Append(id).Append(',');
                }
                if (catCells != null)
                {
                    builder.Append('|');
                    for (var row = 0; row < size; row++)
                    for (var col = 0; col < size; col++)
                    {
                        Transform(size, row, col, transform, out var sourceRow, out var sourceCol);
                        if (catCells.Contains(sourceRow * size + sourceCol))
                            builder.Append(row * size + col).Append(',');
                    }
                }
                var signature = builder.ToString();
                if (best == null || string.CompareOrdinal(signature, best) < 0) best = signature;
            }
            return size + ":" + best;
        }

        private static void Transform(int size, int row, int col, int transform, out int sourceRow, out int sourceCol)
        {
            var reflected = transform >= 4;
            var rotation = transform % 4;
            var r = row;
            var c = reflected ? size - 1 - col : col;
            for (var i = 0; i < rotation; i++)
            {
                var nextR = size - 1 - c;
                c = r;
                r = nextR;
            }
            sourceRow = r;
            sourceCol = c;
        }
    }
}
