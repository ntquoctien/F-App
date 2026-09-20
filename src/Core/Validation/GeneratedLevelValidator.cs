using System;
using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public sealed class GeneratedLevelValidationResult
    {
        private readonly List<string> errors = new();
        public IReadOnlyList<string> Errors => errors;
        public bool IsValid => errors.Count == 0;
        internal void Add(string error) => errors.Add(error);
    }

    public static class GeneratedLevelValidator
    {
        public static GeneratedLevelValidationResult Validate(GeneratedLevelData data)
        {
            var result = new GeneratedLevelValidationResult();
            if (data == null) { result.Add("Generated level data is null."); return result; }

            var width = data.BoardSize.x;
            var height = data.BoardSize.y;
            if (width <= 0 || height <= 0 || width != height)
            {
                result.Add("Board must be a non-empty square.");
                return result;
            }

            if (data.RegionIds.Count != width * height)
                result.Add($"RegionIds count {data.RegionIds.Count} does not match cell count {width * height}.");
            else if (!RegionTopology.AreAllRegionsConnected(width, data.RegionIds, width))
                result.Add("Regions must be non-negative, contain exactly N distinct IDs, and be four-way connected.");

            if (data.SolutionCats.Count != width)
            {
                result.Add($"Solution cat count {data.SolutionCats.Count} does not match board size {width}.");
                return result;
            }

            var rows = new HashSet<int>();
            var columns = new HashSet<int>();
            var regions = new HashSet<int>();
            var cells = new HashSet<int>();
            for (var i = 0; i < data.SolutionCats.Count; i++)
            {
                var cat = data.SolutionCats[i];
                if (cat.Row < 0 || cat.Row >= height || cat.Col < 0 || cat.Col >= width)
                {
                    result.Add($"Solution cat {i} is outside the board.");
                    continue;
                }

                var cell = cat.Row * width + cat.Col;
                if (!cells.Add(cell)) result.Add($"Duplicate solution cat at ({cat.Row},{cat.Col}).");
                if (!rows.Add(cat.Row)) result.Add($"Row {cat.Row} has multiple solution cats.");
                if (!columns.Add(cat.Col)) result.Add($"Column {cat.Col} has multiple solution cats.");
                if (data.RegionIds.Count == width * height && !regions.Add(data.RegionIds[cell]))
                    result.Add($"Region {data.RegionIds[cell]} has multiple solution cats.");

                for (var previousIndex = 0; previousIndex < i; previousIndex++)
                {
                    var previous = data.SolutionCats[previousIndex];
                    if (Math.Abs(previous.Row - cat.Row) <= 1 && Math.Abs(previous.Col - cat.Col) <= 1)
                        result.Add($"Solution cats ({previous.Row},{previous.Col}) and ({cat.Row},{cat.Col}) touch.");
                }
            }

            var solutionCells = new HashSet<int>(cells);
            var initialCells = new HashSet<int>();
            for (var i = 0; i < data.InitialCats.Count; i++)
            {
                var cat = data.InitialCats[i];
                if (cat.Row < 0 || cat.Row >= height || cat.Col < 0 || cat.Col >= width)
                {
                    result.Add($"Initial cat {i} is outside the board.");
                    continue;
                }

                var cell = cat.Row * width + cat.Col;
                if (!initialCells.Add(cell))
                    result.Add($"Duplicate initial cat at ({cat.Row},{cat.Col}).");
                if (!solutionCells.Contains(cell))
                    result.Add($"Initial cat at ({cat.Row},{cat.Col}) is not a solution cat.");
            }

            return result;
        }
    }
}
