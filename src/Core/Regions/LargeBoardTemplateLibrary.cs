using System;
using System.Collections.Generic;

namespace Meowdoku.Generation
{
    public static class LargeBoardTemplateLibrary
    {
        private static readonly int[] Cats9 = { 6, 0, 2, 4, 1, 5, 7, 3, 8 };
        private static readonly int[] Regions9 =
        {
            1,3,3,3,3,3,0,3,3,
            1,2,3,3,3,3,3,3,3,
            1,2,2,3,3,3,3,3,3,
            4,4,4,3,3,3,3,6,6,
            4,4,3,3,3,3,3,3,6,
            7,7,7,3,3,5,6,6,6,
            7,7,7,7,7,6,6,6,8,
            7,7,7,7,7,7,6,8,8,
            7,7,7,7,7,7,7,7,8
        };

        private static readonly int[] Cats10 = { 0, 9, 1, 8, 2, 7, 4, 6, 3, 5 };
        private static readonly int[] Regions10 =
        {
            0,0,4,4,4,4,4,3,3,1,
            0,4,4,4,4,4,3,3,3,1,
            0,2,4,4,4,4,4,7,3,1,
            0,0,4,4,4,7,7,7,3,3,
            8,4,4,8,8,7,7,7,3,3,
            8,8,4,8,7,7,7,5,5,3,
            8,8,8,8,6,6,7,5,5,3,
            8,8,8,8,9,7,7,9,5,3,
            8,8,8,8,9,9,9,9,9,3,
            8,8,8,8,9,9,9,9,9,3
        };

        // 11x11 is a proof-preserving extension of the verified 10x10
        // fixture. Region 10 is a singleton at (10,10), so that cat is
        // forced and the remaining puzzle reduces exactly to 10x10.
        private static readonly int[] Cats11 =
            { 0, 9, 1, 8, 2, 7, 4, 6, 3, 5, 10 };
        private static readonly int[] Regions11 = BuildRegions11();

        // 12x12 inserts two columns around the verified 10x10 fixture.
        // Singleton regions force (10,0) and (11,11); after removing those
        // rows/columns the remaining puzzle is exactly the 10x10 fixture.
        private static readonly int[] Cats12 =
            { 1, 10, 2, 9, 3, 8, 5, 7, 4, 6, 0, 11 };
        private static readonly int[] Regions12 = BuildRegions12();

        // Verified 7x7 R3 fixture. Larger R3 templates insert forced rows
        // around this fixture, preserving its unique R3 core without asking
        // the cat-solution generator to target a difficulty.
        private static readonly int[] R3BaseCats = { 0, 4, 6, 3, 1, 5, 2 };
        private static readonly int[] R3BaseRegions =
        {
            0,2,2,1,1,1,1,
            2,2,2,2,1,2,2,
            3,3,2,2,2,2,2,
            4,3,3,3,2,2,2,
            4,4,4,3,3,5,5,
            6,6,6,5,5,5,5,
            6,6,6,5,5,5,5
        };

        public static bool TryGet(
            int size,
            out IReadOnlyList<int> regionIds,
            out IReadOnlyList<CellPosition> solutionCats)
        {
            int[] sourceRegions;
            int[] sourceColumns;
            if (size == 9) { sourceRegions = Regions9; sourceColumns = Cats9; }
            else if (size == 10) { sourceRegions = Regions10; sourceColumns = Cats10; }
            else if (size == 11) { sourceRegions = Regions11; sourceColumns = Cats11; }
            else if (size == 12) { sourceRegions = Regions12; sourceColumns = Cats12; }
            else
            {
                regionIds = Array.Empty<int>();
                solutionCats = Array.Empty<CellPosition>();
                return false;
            }

            var regions = (int[])sourceRegions.Clone();
            var cats = new CellPosition[size];
            for (var row = 0; row < size; row++)
                cats[row] = new CellPosition(row, sourceColumns[row]);
            regionIds = regions;
            solutionCats = cats;
            return true;
        }

        public static bool TryGet(
            int size,
            DifficultyRank target,
            out IReadOnlyList<int> regionIds,
            out IReadOnlyList<CellPosition> solutionCats)
        {
            if (target == DifficultyRank.R3 && size >= 9 && size <= 12)
                return TryBuildR3Extension(
                    size, out regionIds, out solutionCats);
            return TryGet(size, out regionIds, out solutionCats);
        }

        private static bool TryBuildR3Extension(
            int size,
            out IReadOnlyList<int> regionIds,
            out IReadOnlyList<CellPosition> solutionCats)
        {
            var mappedColumns = size switch
            {
                9 => new[] { 0, 1, 2, 3, 4, 5, 7 },
                10 => new[] { 0, 1, 2, 3, 4, 5, 7 },
                11 => new[] { 0, 1, 2, 3, 4, 5, 6 },
                12 => new[] { 0, 1, 2, 3, 6, 7, 8 },
                _ => null
            };
            var extraColumns = size switch
            {
                9 => new[] { 6, 8 },
                10 => new[] { 8, 6, 9 },
                11 => new[] { 8, 10, 7, 9 },
                12 => new[] { 4, 9, 11, 5, 10 },
                _ => null
            };
            if (mappedColumns == null || extraColumns == null)
            {
                regionIds = Array.Empty<int>();
                solutionCats = Array.Empty<CellPosition>();
                return false;
            }

            var regions = new int[size * size];
            for (var i = 0; i < regions.Length; i++) regions[i] = -1;
            var cats = new List<CellPosition>(size);
            for (var sourceRow = 0; sourceRow < 7; sourceRow++)
            {
                var row = sourceRow;
                cats.Add(new CellPosition(
                    row, mappedColumns[R3BaseCats[sourceRow]]));
                for (var column = 0; column < 7; column++)
                    regions[row * size + mappedColumns[column]] =
                        R3BaseRegions[sourceRow * 7 + column];
            }

            for (var i = 0; i < extraColumns.Length; i++)
            {
                var row = 7 + i;
                var cell = row * size + extraColumns[i];
                regions[cell] = 7 + i;
                cats.Add(new CellPosition(row, extraColumns[i]));
            }

            // Multi-source flood keeps every inherited region connected and
            // distributes inserted cells across the verified base topology.
            var queue = new Queue<int>();
            for (var cell = 0; cell < regions.Length; cell++)
                if (regions[cell] >= 0 && regions[cell] < 7) queue.Enqueue(cell);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                var row = cell / size;
                var column = cell % size;
                TryClaim(row - 1, column, regions[cell]);
                TryClaim(row + 1, column, regions[cell]);
                TryClaim(row, column - 1, regions[cell]);
                TryClaim(row, column + 1, regions[cell]);
            }

            cats.Sort((left, right) => left.Row.CompareTo(right.Row));
            regionIds = regions;
            solutionCats = cats;
            return true;

            void TryClaim(int row, int column, int region)
            {
                if (row < 0 || row >= size || column < 0 || column >= size)
                    return;
                var cell = row * size + column;
                if (regions[cell] != -1) return;
                regions[cell] = region;
                queue.Enqueue(cell);
            }
        }

        private static int[] BuildRegions11()
        {
            const int oldSize = 10;
            const int size = 11;
            var result = new int[size * size];
            for (var row = 0; row < oldSize; row++)
            {
                for (var col = 0; col < oldSize; col++)
                    result[row * size + col] =
                        Regions10[row * oldSize + col];
                result[row * size + 10] =
                    Regions10[row * oldSize + 9];
            }
            for (var col = 0; col < oldSize; col++)
                result[10 * size + col] =
                    Regions10[9 * oldSize + col];
            result[10 * size + 10] = 10;
            return result;
        }

        private static int[] BuildRegions12()
        {
            const int oldSize = 10;
            const int size = 12;
            var result = new int[size * size];
            for (var row = 0; row < oldSize; row++)
            {
                for (var oldCol = 0; oldCol < oldSize; oldCol++)
                    result[row * size + oldCol + 1] =
                        Regions10[row * oldSize + oldCol];
                result[row * size] = result[row * size + 1];
                result[row * size + 11] = result[row * size + 10];
            }

            result[10 * size] = 10;
            for (var col = 1; col < size; col++)
                result[10 * size + col] = result[9 * size + col];

            result[11 * size] = result[10 * size + 1];
            for (var col = 1; col <= 10; col++)
                result[11 * size + col] = result[10 * size + col];
            result[11 * size + 11] = 11;
            return result;
        }
    }
}
