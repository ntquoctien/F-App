using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public sealed class CertifiedLogicBlueprintFixture
    {
        private readonly int[] regionIds;
        private readonly CellPosition[] cats;

        public string BlueprintId { get; }
        public string FamilyId { get; }
        public int FamilyVersion { get; }
        public int Variant { get; }
        public DifficultyRank TargetTier { get; }
        public BlueprintTransformKind Transform { get; }
        public IReadOnlyList<int> RegionIds => regionIds;
        public IReadOnlyList<CellPosition> Cats => cats;
        public ProtectedLogicCore ProtectedCore { get; }

        public CertifiedLogicBlueprintFixture(
            string id,
            string familyId,
            int familyVersion,
            int variant,
            DifficultyRank tier,
            BlueprintTransformKind transform,
            IReadOnlyList<int> regions,
            IReadOnlyList<CellPosition> solutionCats,
            ProtectedLogicCore protectedCore)
        {
            BlueprintId = id ?? string.Empty;
            FamilyId = familyId ?? string.Empty;
            FamilyVersion = familyVersion;
            Variant = variant;
            TargetTier = tier;
            Transform = transform;
            regionIds = regions.ToArray();
            cats = solutionCats.OrderBy(value => value.Row)
                .ThenBy(value => value.Col).ToArray();
            ProtectedCore = protectedCore;
        }
    }

    /// <summary>
    /// Builds target-specific, proof-preserving blueprint fixtures. The
    /// family's certified logic kernel is protected first; additional
    /// rows/columns are completed around it. R4 completion deliberately lets
    /// every region grow so a scaled board remains a full-board puzzle rather
    /// than a small certified kernel padded with forced singleton regions.
    /// </summary>
    public static class CertifiedLogicBlueprintConstructor
    {
        public static bool TryBuild(
            int size,
            DifficultyRank tier,
            int seed,
            int variant,
            out CertifiedLogicBlueprintFixture fixture)
        {
            var families = LogicBlueprintFamilyRegistry.Compatible(size, tier);
            if (families.Count == 0)
            {
                fixture = null;
                return false;
            }
            var family = families[Math.Abs(variant) % families.Count];
            return TryBuild(size, family, seed,
                Math.Abs(variant) / families.Count, out fixture);
        }

        public static bool TryBuild(
            int size,
            LogicBlueprintFamilyDefinition family,
            int seed,
            int variant,
            out CertifiedLogicBlueprintFixture fixture)
        {
            fixture = null;
            if (family == null || !family.Supports(size)) return false;

            var tier = family.TargetTier;
            var kernelRegions = family.KernelRegions;
            var kernelCats = family.KernelCatColumns;
            var kernelSize = family.CoreSize;
            if (!TryLayoutColumns(size, kernelCats, kernelSize,
                    DeterministicRandom.DeriveSeed(seed, variant),
                    out var mappedColumns, out var extraColumns)) return false;

            var regions = Enumerable.Repeat(-1, size * size).ToArray();
            var cats = new List<CellPosition>(size);
            var protectedMask = new bool[size * size];
            var protectedOwners = Enumerable.Repeat(-1, size * size).ToArray();

            for (var row = 0; row < kernelSize; row++)
            {
                cats.Add(new CellPosition(row,
                    mappedColumns[kernelCats[row]]));
                for (var sourceColumn = 0;
                     sourceColumn < kernelSize; sourceColumn++)
                {
                    var cell = row * size + mappedColumns[sourceColumn];
                    regions[cell] =
                        kernelRegions[row * kernelSize + sourceColumn];
                    protectedMask[cell] = true;
                    protectedOwners[cell] =
                        kernelRegions[row * kernelSize + sourceColumn];
                }
            }

            for (var row = kernelSize; row < size; row++)
            {
                var region = row;
                var columnForCat = extraColumns[row - kernelSize];
                var cell = row * size + columnForCat;
                regions[cell] = region;
                protectedMask[cell] = true;
                protectedOwners[cell] = region;
                cats.Add(new CellPosition(row, columnForCat));
            }

            if (tier == DifficultyRank.R4 &&
                !BuildR4AuxiliaryDependencyChain(
                    size, kernelSize, regions, cats))
                return false;

            if (!CompleteFiller(size, kernelSize, regions,
                    tier == DifficultyRank.R4, cats,
                    DeterministicRandom.DeriveSeed(seed, variant)))
                return false;

            if (tier == DifficultyRank.R4 &&
                family.ForbiddenDegenerationPatterns.Contains(
                    "singleton-opening") &&
                !TryRemoveAuxiliarySingleton(size, kernelSize, regions,
                    cats, seed, variant))
                return false;

            if (variant > 0)
                ApplyBlueprintPlacementVariant(
                    size, tier, regions, cats, seed, variant);
            for (var cell = 0; cell < protectedMask.Length; cell++)
                if (protectedMask[cell]) protectedOwners[cell] = regions[cell];

            if (!RegionTopology.AreAllRegionsConnected(size, regions, size))
                return false;

            var transforms = family.AllowedTransforms;
            if (transforms.Count == 0) return false;
            var transformIndex = (int)((uint)DeterministicRandom.DeriveSeed(
                seed, variant) % (uint)transforms.Count);
            var transform = transforms[transformIndex];
            Transform(size, transform, regions, cats,
                protectedOwners, protectedMask,
                out var finalRegions, out var finalCats,
                out var finalOwners, out var finalMask);
            fixture = new CertifiedLogicBlueprintFixture(
                $"{family.FamilyId}-V{variant}-{transform}",
                family.FamilyId, family.FamilyVersion, variant, tier,
                transform, finalRegions, finalCats,
                new ProtectedLogicCore(size, finalOwners, finalMask));
            return true;
        }

        private static bool TryLayoutColumns(
            int size,
            IReadOnlyList<int> kernelCats,
            int kernelSize,
            int seed,
            out int[] mapped,
            out int[] extras)
        {
            var layouts = new List<(int[] mapped, int[] extras)>();
            for (var start = 0; start <= size - kernelSize; start++)
            {
                var candidateMap = Enumerable.Range(start, kernelSize)
                    .ToArray();
                var valid = true;
                for (var row = 1; row < kernelSize; row++)
                    if (Math.Abs(candidateMap[kernelCats[row]] -
                                 candidateMap[kernelCats[row - 1]]) <= 1)
                    {
                        valid = false;
                        break;
                    }
                if (!valid) continue;
                var used = new HashSet<int>(candidateMap);
                var available = Enumerable.Range(0, size)
                    .Where(value => !used.Contains(value))
                    .OrderBy(value => Math.Abs(
                        DeterministicRandom.DeriveSeed(seed, value)))
                    .ThenBy(value => value).ToArray();
                var ordered = new int[available.Length];
                if (OrderExtra(0,
                        candidateMap[kernelCats[kernelSize - 1]],
                        available, ordered))
                    layouts.Add((candidateMap, ordered));
            }
            if (layouts.Count == 0)
            {
                mapped = Array.Empty<int>();
                extras = Array.Empty<int>();
                return false;
            }
            var selected = (int)((uint)seed % (uint)layouts.Count);
            mapped = layouts[selected].mapped;
            extras = layouts[selected].extras;
            return true;

            bool OrderExtra(
                int index,
                int prior,
                IReadOnlyList<int> available,
                int[] ordered)
            {
                if (index == available.Count) return true;
                for (var i = 0; i < available.Count; i++)
                {
                    var value = available[i];
                    if (ordered.Take(index).Contains(value) ||
                        Math.Abs(value - prior) <= 1) continue;
                    ordered[index] = value;
                    if (OrderExtra(index + 1, value, available, ordered))
                        return true;
                }
                return false;
            }
        }

        private static bool CompleteFiller(
            int size,
            int kernelSize,
            int[] regions,
            bool allowClosedAuxiliaryComponents,
            IReadOnlyList<CellPosition> cats,
            int seed)
        {
            while (regions.Any(value => value < 0))
            {
                var bestCell = -1;
                var bestOwner = -1;
                var bestSize = int.MaxValue;
                var bestTie = int.MaxValue;
                for (var cell = 0; cell < regions.Length; cell++)
                {
                    if (regions[cell] >= 0) continue;
                    foreach (var owner in AdjacentBaseOwners(
                                 cell, size, kernelSize, regions))
                    {
                        var ownerSize = regions.Count(value => value == owner);
                        var tie = Math.Abs(DeterministicRandom.DeriveSeed(
                            seed ^ cell, owner));
                        if (ownerSize > bestSize ||
                            ownerSize == bestSize && tie > bestTie ||
                            ownerSize == bestSize && tie == bestTie &&
                            (bestCell >= 0 && cell > bestCell)) continue;
                        bestCell = cell;
                        bestOwner = owner;
                        bestSize = ownerSize;
                        bestTie = tie;
                    }
                }
                if (bestCell < 0)
                {
                    if (allowClosedAuxiliaryComponents &&
                        TryAssignClosedAuxiliaryComponent(
                            size, kernelSize, regions, cats))
                        continue;
                    return false;
                }
                regions[bestCell] = bestOwner;
            }
            return true;
        }

        private static IEnumerable<int> AdjacentBaseOwners(
            int cell,
            int size,
            int kernelSize,
            IReadOnlyList<int> regions)
        {
            var row = cell / size;
            var column = cell % size;
            var owners = new SortedSet<int>();
            Add(row - 1, column);
            Add(row, column - 1);
            Add(row, column + 1);
            Add(row + 1, column);
            return owners;

            void Add(int targetRow, int targetColumn)
            {
                if (targetRow < 0 || targetRow >= size || targetColumn < 0 ||
                    targetColumn >= size) return;
                var owner = regions[targetRow * size + targetColumn];
                if (owner >= 0 && owner < kernelSize) owners.Add(owner);
            }
        }

        private static bool TryAssignClosedAuxiliaryComponent(
            int size,
            int kernelSize,
            int[] regions,
            IReadOnlyList<CellPosition> cats)
        {
            var start = Array.FindIndex(regions, value => value < 0);
            if (start < 0) return false;
            var component = new SortedSet<int> { start };
            var queue = new Queue<int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                foreach (var neighbor in OrthogonalNeighbors(cell, size))
                    if (regions[neighbor] < 0 && component.Add(neighbor))
                        queue.Enqueue(neighbor);
            }

            var owners = component.SelectMany(cell =>
                    OrthogonalNeighbors(cell, size))
                .Select(cell => regions[cell])
                .Where(owner => owner >= kernelSize)
                .Distinct().OrderByDescending(owner => owner).ToArray();
            foreach (var owner in owners)
            {
                var valid = component.All(cell => ConflictsWithEarlierCat(
                    cell, size, owner, cats));
                if (!valid) continue;
                foreach (var cell in component) regions[cell] = owner;
                return true;
            }
            return false;
        }

        private static bool ConflictsWithEarlierCat(
            int cell,
            int size,
            int owner,
            IReadOnlyList<CellPosition> cats)
        {
            var row = cell / size;
            var column = cell % size;
            for (var index = 0; index < cats.Count; index++)
            {
                var cat = cats[index];
                if (cat.Row >= owner) continue;
                if (cat.Row == row || cat.Col == column ||
                    Math.Abs(cat.Row - row) <= 1 &&
                    Math.Abs(cat.Col - column) <= 1)
                    return true;
            }
            return false;
        }

        private static IEnumerable<int> OrthogonalNeighbors(
            int cell,
            int size)
        {
            var row = cell / size;
            var column = cell % size;
            if (row > 0) yield return cell - size;
            if (column > 0) yield return cell - 1;
            if (column + 1 < size) yield return cell + 1;
            if (row + 1 < size) yield return cell + size;
        }

        private static bool BuildR4AuxiliaryDependencyChain(
            int size,
            int kernelSize,
            int[] regions,
            IReadOnlyList<CellPosition> cats)
        {
            // Keep at most the first auxiliary region as the intentional
            // RegionSingle trigger. Every later auxiliary region receives a
            // connected candidate in the preceding row. Once that row's cat
            // is placed the candidate is removed, so the auxiliary regions
            // form a deterministic dependency chain instead of independent
            // one-cell answer reveals.
            for (var region = kernelSize + 1; region < size; region++)
            {
                var cat = cats[region];
                var bridge = (cat.Row - 1) * size + cat.Col;
                if (bridge < 0 || bridge >= regions.Length ||
                    cats.Any(value =>
                        value.Row * size + value.Col == bridge) ||
                    regions[bridge] >= 0)
                    return false;
                regions[bridge] = region;
            }
            return true;
        }

        private static bool TryRemoveAuxiliarySingleton(
            int size,
            int auxiliaryRegion,
            int[] regions,
            IReadOnlyList<CellPosition> cats,
            int seed,
            int variant)
        {
            if (regions.Count(value => value == auxiliaryRegion) != 1)
                return true;
            var cat = cats[auxiliaryRegion];
            var catCells = new HashSet<int>(cats.Select(value =>
                value.Row * size + value.Col));
            var candidates = OrthogonalNeighbors(
                    cat.Row * size + cat.Col, size)
                .Where(cell => !catCells.Contains(cell) &&
                               regions[cell] != auxiliaryRegion)
                .OrderBy(cell => Math.Abs(DeterministicRandom.DeriveSeed(
                    seed ^ variant, cell)))
                .ThenBy(cell => cell)
                .ToArray();
            foreach (var cell in candidates)
            {
                var donor = regions[cell];
                regions[cell] = auxiliaryRegion;
                var connected = RegionTopology.AreAllRegionsConnected(
                    size, regions, size);
                var solutionValid = connected &&
                    UniquenessGuidedRepair.IsSolutionValidForRegions(
                        size, regions, cats);
                if (solutionValid)
                {
                    var limits = new SolverLimits(4000000, size);
                    var exact = IndependentSolutionCounter.Count(
                        size, regions, limits);
                    var human = exact.Status == SolutionCountStatus.Unique &&
                                SolutionsMatch(exact.UniqueSolution, cats)
                        ? HumanDifficultyEvaluator.Evaluate(
                            size, regions,
                            new HumanSolverBudgetProfile(
                                4000000, 4000000, 4000000, 2048, 2),
                            DifficultyRank.R4)
                        : null;
                    if (human?.Status == HumanSolveStatus.Solved &&
                        human.ActualDifficulty == DifficultyRank.R4 &&
                        human.Metrics.AssumptionCount == 0)
                        return true;
                }
                regions[cell] = donor;
            }
            return false;
        }

        private static bool SolutionsMatch(
            IReadOnlyList<CellPosition> left,
            IReadOnlyList<CellPosition> right)
        {
            if (left == null || right == null || left.Count != right.Count)
                return false;
            return left.OrderBy(value => value.Row)
                .ThenBy(value => value.Col)
                .Select(value => $"{value.Row}:{value.Col}")
                .SequenceEqual(right.OrderBy(value => value.Row)
                    .ThenBy(value => value.Col)
                    .Select(value => $"{value.Row}:{value.Col}"));
        }

        private static void ApplyBlueprintPlacementVariant(
            int size,
            DifficultyRank tier,
            int[] regions,
            IReadOnlyList<CellPosition> cats,
            int seed,
            int variant)
        {
            var catCells = new HashSet<int>(cats.Select(value =>
                value.Row * size + value.Col));
            var candidates = new List<(int cell, int owner, int tie)>();
            for (var cell = 0; cell < regions.Length; cell++)
            {
                if (catCells.Contains(cell)) continue;
                var row = cell / size;
                var column = cell % size;
                var neighbors = new SortedSet<int>();
                Add(row - 1, column); Add(row, column - 1);
                Add(row, column + 1); Add(row + 1, column);
                foreach (var owner in neighbors)
                {
                    var copy = (int[])regions.Clone();
                    copy[cell] = owner;
                    if (!RegionTopology.AreAllRegionsConnected(
                            size, copy, size) ||
                        !UniquenessGuidedRepair.IsSolutionValidForRegions(
                            size, copy, cats)) continue;
                    var limits = new SolverLimits(4000000, size);
                    var exact = IndependentSolutionCounter.Count(
                        size, copy, limits);
                    if (exact.Status != SolutionCountStatus.Unique ||
                        !SameSolution(exact.UniqueSolution, cats)) continue;
                    var human = HumanDifficultyEvaluator.Evaluate(
                        size, copy,
                        new HumanSolverBudgetProfile(
                            4000000, 4000000, 4000000, 2048, 2),
                        DifficultyRank.R4);
                    if (human.Status != HumanSolveStatus.Solved ||
                        human.ActualDifficulty != tier) continue;
                    candidates.Add((cell, owner,
                        DeterministicRandom.DeriveSeed(
                            seed ^ variant, cell * 31 + owner)));
                }

                void Add(int targetRow, int targetColumn)
                {
                    if (targetRow < 0 || targetRow >= size ||
                        targetColumn < 0 || targetColumn >= size) return;
                    var owner = regions[targetRow * size + targetColumn];
                    if (owner != regions[cell]) neighbors.Add(owner);
                }
            }
            if (candidates.Count == 0) return;
            var ordered = candidates.OrderBy(value => value.tie)
                .ThenBy(value => value.cell).ThenBy(value => value.owner)
                .ToArray();
            var selected = ordered[(variant - 1) % ordered.Length];
            regions[selected.cell] = selected.owner;

            static bool SameSolution(
                IReadOnlyList<CellPosition> left,
                IReadOnlyList<CellPosition> right)
            {
                if (left == null || right == null ||
                    left.Count != right.Count) return false;
                var orderedLeft = left.OrderBy(value => value.Row)
                    .ThenBy(value => value.Col).ToArray();
                var orderedRight = right.OrderBy(value => value.Row)
                    .ThenBy(value => value.Col).ToArray();
                for (var i = 0; i < orderedLeft.Length; i++)
                    if (orderedLeft[i].Row != orderedRight[i].Row ||
                        orderedLeft[i].Col != orderedRight[i].Col)
                        return false;
                return true;
            }
        }

        private static void Transform(
            int size,
            BlueprintTransformKind transform,
            IReadOnlyList<int> regions,
            IReadOnlyList<CellPosition> cats,
            IReadOnlyList<int> protectedOwners,
            IReadOnlyList<bool> protectedMask,
            out int[] finalRegions,
            out CellPosition[] finalCats,
            out int[] finalOwners,
            out bool[] finalMask)
        {
            finalRegions = new int[size * size];
            finalOwners = Enumerable.Repeat(-1, size * size).ToArray();
            finalMask = new bool[size * size];
            for (var cell = 0; cell < size * size; cell++)
            {
                var source = new CellPosition(cell / size, cell % size);
                var target = BlueprintTransform.Apply(source, size, transform);
                var targetCell = target.Row * size + target.Col;
                finalRegions[targetCell] = regions[cell];
                if (!protectedMask[cell]) continue;
                finalMask[targetCell] = true;
                finalOwners[targetCell] = protectedOwners[cell];
            }
            finalCats = cats.Select(value =>
                    BlueprintTransform.Apply(value, size, transform))
                .OrderBy(value => value.Row).ThenBy(value => value.Col)
                .ToArray();
        }
    }
}
