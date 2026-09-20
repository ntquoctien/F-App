using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public sealed class SolutionDifferenceMask
    {
        public IReadOnlyList<int> Cells { get; }
        public IReadOnlyList<int> Rows { get; }
        public IReadOnlyList<int> Columns { get; }

        private SolutionDifferenceMask(
            IReadOnlyList<int> cells,
            IReadOnlyList<int> rows,
            IReadOnlyList<int> columns)
        {
            Cells = cells ?? Array.Empty<int>();
            Rows = rows ?? Array.Empty<int>();
            Columns = columns ?? Array.Empty<int>();
        }

        public static SolutionDifferenceMask Build(
            int size,
            IReadOnlyList<CellPosition> target,
            params IReadOnlyList<CellPosition>[] alternatives)
        {
            if (size <= 0 || target == null || target.Count != size)
                return new SolutionDifferenceMask(null, null, null);

            var targetColumns = new int[size];
            for (var row = 0; row < size; row++) targetColumns[row] = -1;
            for (var i = 0; i < target.Count; i++)
                if (target[i].Row >= 0 && target[i].Row < size)
                    targetColumns[target[i].Row] = target[i].Col;

            var cells = new HashSet<int>();
            var rows = new HashSet<int>();
            var columns = new HashSet<int>();
            if (alternatives != null)
                for (var alternativeIndex = 0;
                     alternativeIndex < alternatives.Length;
                     alternativeIndex++)
                {
                    var alternative = alternatives[alternativeIndex];
                    if (alternative == null || alternative.Count != size)
                        continue;
                    for (var i = 0; i < alternative.Count; i++)
                    {
                        var cat = alternative[i];
                        if (cat.Row < 0 || cat.Row >= size ||
                            cat.Col < 0 || cat.Col >= size ||
                            targetColumns[cat.Row] == cat.Col)
                            continue;
                        cells.Add(cat.Row * size + cat.Col);
                        rows.Add(cat.Row);
                        columns.Add(cat.Col);
                        if (targetColumns[cat.Row] >= 0)
                        {
                            cells.Add(cat.Row * size + targetColumns[cat.Row]);
                            columns.Add(targetColumns[cat.Row]);
                        }
                    }
                }

            return new SolutionDifferenceMask(
                cells.OrderBy(value => value).ToArray(),
                rows.OrderBy(value => value).ToArray(),
                columns.OrderBy(value => value).ToArray());
        }
    }
}
