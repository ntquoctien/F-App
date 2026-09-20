using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    public enum RegionStrategy { Balanced, Compact, Irregular, Directional, Mixed }
    public enum RegionGenerationStatus { Success, InvalidRequest, LimitReached }

    public sealed class RegionGenerationResult
    {
        public RegionGenerationStatus Status { get; }
        public IReadOnlyList<int> RegionIds { get; }
        public int Steps { get; }
        public RegionConstructionDiagnostics ConstructionDiagnostics { get; }
        public RegionGenerationResult(
            RegionGenerationStatus status,
            IReadOnlyList<int> regionIds,
            int steps,
            RegionConstructionDiagnostics diagnostics = null)
        {
            Status = status;
            RegionIds = regionIds ?? Array.Empty<int>();
            Steps = steps;
            ConstructionDiagnostics = diagnostics;
        }
    }

    public static class SeededRegionGenerator
    {
        private struct Candidate { public int region; public int cell; public Candidate(int r, int c) { region = r; cell = c; } }

        public static RegionGenerationResult Generate(int size, IReadOnlyList<CellPosition> seeds, RegionStrategy strategy, int seed, int maxSteps)
            => Generate(size, seeds, strategy, seed, maxSteps, null);

        public static RegionGenerationResult Generate(
            int size,
            IReadOnlyList<CellPosition> seeds,
            RegionStrategy strategy,
            int seed,
            int maxSteps,
            DifficultyGenerationRecipe? recipe)
            => Generate(size, seeds, strategy, seed, maxSteps, recipe,
                RegionConstructionMode.Legacy, false);

        public static RegionGenerationResult Generate(
            int size,
            IReadOnlyList<CellPosition> seeds,
            RegionStrategy strategy,
            int seed,
            int maxSteps,
            DifficultyGenerationRecipe? recipe,
            RegionConstructionMode mode,
            bool captureTrace = false,
            DifficultyConstructionFeedback feedback = null,
            bool legacyFallbackUsed = false)
        {
            if (size < 1 || seeds == null || seeds.Count != size || maxSteps < size) return new RegionGenerationResult(RegionGenerationStatus.InvalidRequest, null, 0);
            var regions = new int[size * size];
            for (var i = 0; i < regions.Length; i++) regions[i] = -1;
            var counts = new int[size];
            for (var r = 0; r < size; r++)
            {
                var cat = seeds[r];
                if (cat.Row < 0 || cat.Row >= size || cat.Col < 0 || cat.Col >= size) return new RegionGenerationResult(RegionGenerationStatus.InvalidRequest, null, 0);
                var index = cat.Row * size + cat.Col;
                if (regions[index] >= 0) return new RegionGenerationResult(RegionGenerationStatus.InvalidRequest, null, 0);
                regions[index] = r; counts[r] = 1;
            }
            var random = new DeterministicRandom(seed);
            if (mode == RegionConstructionMode.Legacy && recipe.HasValue &&
                recipe.Value.LogicalScaffoldWeight > 0 &&
                TryGenerateConnectedScaffold(
                    size, seeds, strategy, seed, maxSteps,
                    out var scaffoldRegions, out var scaffoldSteps))
                return new RegionGenerationResult(
                    RegionGenerationStatus.Success,
                    scaffoldRegions,
                    scaffoldSteps);
            var logicalOwners = BuildLogicalScaffold(
                size, seeds, recipe, seed);
            var guidedRecipe = DifficultyConstructionRecipe.ForTier(
                recipe?.TargetTier ?? DifficultyRank.R1);
            var trace = captureTrace
                ? new List<RegionConstructionTraceStep>()
                : null;
            var diagnostics = new RegionConstructionDiagnostics(
                mode, guidedRecipe, trace);
            diagnostics.LegacyFallbackUsed = legacyFallbackUsed;
            var constructionState = new RegionConstructionState(
                size, regions, feedback);
            var steps = 0;
            while (true)
            {
                var candidates = CollectCandidates(size, regions);
                if (candidates.Count == 0) break;
                if (++steps > maxSteps) return new RegionGenerationResult(RegionGenerationStatus.LimitReached, null, steps);
                Candidate choice;
                if (mode == RegionConstructionMode.DifficultyGuided &&
                    recipe.HasValue &&
                    recipe.Value.TargetTier <= DifficultyRank.R4)
                {
                    // Consume the exact legacy selection stream first. Guided
                    // construction only overrides it when normalized logic
                    // evidence clears a conservative tier-specific margin.
                    var safeGeometryRecipe = guidedRecipe.Tier ==
                        DifficultyRank.R1
                        ? recipe
                        : DifficultyGenerationRecipe.ForTier(
                            DifficultyRank.R1, size);
                    var legacyChoice = Choose(
                        candidates, size, regions, counts, seeds,
                        logicalOwners, strategy, safeGeometryRecipe, random);
                    var frontier = candidates.Select(value =>
                        new RegionFrontierCandidate(
                            value.region, value.cell)).ToArray();
                    var selected = DifficultyGuidedRegionConstructor.Select(
                        steps, size, regions, frontier, constructionState,
                        strategy, guidedRecipe, seed, diagnostics, trace,
                        new RegionFrontierCandidate(
                            legacyChoice.region, legacyChoice.cell),
                        ShouldPermitGuidedOverride(
                            constructionState, guidedRecipe.Tier, size)
                            ? guidedRecipe.Tier switch
                            {
                                DifficultyRank.R2 => 1500,
                                DifficultyRank.R3 => 500,
                                DifficultyRank.R4 => 1500,
                                _ => 3000
                            }
                            : int.MaxValue);
                    choice = new Candidate(
                        selected.RegionId, selected.CellIndex);
                }
                else
                    choice = Choose(
                        candidates,
                        size,
                        regions,
                        counts,
                        seeds,
                        logicalOwners,
                        strategy,
                        recipe,
                        random);
                regions[choice.cell] = choice.region;
                counts[choice.region]++;
                constructionState.ForcedOpportunityCount =
                    diagnostics.ForcedOpportunityCount;
                constructionState.LineLockOpportunityCount =
                    diagnostics.LineLockOpportunityCount;
                constructionState.MultiUnitOpportunityCount =
                    diagnostics.MultiUnitOpportunityCount;
                constructionState.AmbiguityEstimate =
                    diagnostics.AmbiguityEstimate;
                constructionState.Apply(
                    choice.region, choice.cell, true,
                    guidedRecipe.Tier);
                diagnostics.ProbeCount = constructionState.ProbeCount;
            }
            for (var i = 0; i < regions.Length; i++) if (regions[i] < 0) return new RegionGenerationResult(RegionGenerationStatus.LimitReached, null, steps);
            return new RegionGenerationResult(
                RegionGenerationStatus.Success, regions, steps, diagnostics);
        }

        private static List<Candidate> CollectCandidates(
            int size,
            int[] regions)
        {
            var result = new List<Candidate>();
            for (var cell = 0; cell < regions.Length; cell++) if (regions[cell] < 0)
            {
                var row = cell / size; var col = cell % size;
                AddNeighbor(row - 1, col); AddNeighbor(row + 1, col); AddNeighbor(row, col - 1); AddNeighbor(row, col + 1);
                void AddNeighbor(int r, int c)
                {
                    if (r < 0 || r >= size || c < 0 || c >= size)
                        return;
                    var neighbor = r * size + c;
                    if (regions[neighbor] < 0)
                        return;
                    result.Add(new Candidate(regions[neighbor], cell));
                }
            }
            return result;
        }

        private static Candidate Choose(
            List<Candidate> choices,
            int size,
            int[] regions,
            int[] counts,
            IReadOnlyList<CellPosition> seeds,
            IReadOnlyList<int> logicalOwners,
            RegionStrategy strategy,
            DifficultyGenerationRecipe? recipe,
            DeterministicRandom random)
        {
            if (strategy == RegionStrategy.Irregular &&
                (!recipe.HasValue || IsNeutral(recipe.Value)))
                return choices[random.Next(0, choices.Count)];
            var best = choices[0]; var bestScore = int.MinValue;
            for (var i = 0; i < choices.Count; i++)
            {
                var choice = choices[i]; var sameNeighbors = CountNeighbors(size, regions, choice.cell, choice.region);
                var score = strategy == RegionStrategy.Irregular
                    ? random.Next(0, 101)
                    : strategy == RegionStrategy.Compact ? sameNeighbors * 100 - counts[choice.region]
                    : strategy == RegionStrategy.Directional ? ((choice.cell / size) + (choice.cell % size)) * 10 - counts[choice.region]
                    : strategy == RegionStrategy.Mixed ? (sameNeighbors * 17 - counts[choice.region] + random.Next(0, 7))
                    : -counts[choice.region] * 100 + sameNeighbors;
                if (recipe.HasValue)
                    score += RecipeScore(
                        choice,
                        size,
                        regions,
                        counts,
                        seeds,
                        logicalOwners,
                        sameNeighbors,
                        recipe.Value,
                        random);
                if (score > bestScore) { bestScore = score; best = choice; }
            }
            return best;
        }

        private static bool IsNeutral(DifficultyGenerationRecipe recipe) =>
            recipe.BalanceWeight == 0 &&
            recipe.CompactnessWeight == 0 &&
            recipe.NewRowSpanWeight == 0 &&
            recipe.NewColumnSpanWeight == 0 &&
            recipe.SeedAxisWeight == 0 &&
            recipe.GrowthConcentrationWeight == 0 &&
            recipe.FrontierNoise == 0 &&
            recipe.LogicalScaffoldWeight == 0;

        private static int RecipeScore(
            Candidate choice,
            int size,
            int[] regions,
            int[] counts,
            IReadOnlyList<CellPosition> seeds,
            IReadOnlyList<int> logicalOwners,
            int sameNeighbors,
            DifficultyGenerationRecipe recipe,
            DeterministicRandom random)
        {
            var row = choice.cell / size;
            var column = choice.cell % size;
            var hasRow = false;
            var hasColumn = false;
            for (var cell = 0; cell < regions.Length; cell++)
            {
                if (regions[cell] != choice.region) continue;
                if (cell / size == row) hasRow = true;
                if (cell % size == column) hasColumn = true;
            }
            var seed = seeds[choice.region];
            var seedAxis = row == seed.Row || column == seed.Col ? 1 : 0;
            return -counts[choice.region] * recipe.BalanceWeight +
                   counts[choice.region] * recipe.GrowthConcentrationWeight +
                   sameNeighbors * recipe.CompactnessWeight +
                   (hasRow ? 0 : recipe.NewRowSpanWeight) +
                   (hasColumn ? 0 : recipe.NewColumnSpanWeight) +
                   seedAxis * recipe.SeedAxisWeight +
                   (logicalOwners != null &&
                    logicalOwners[choice.cell] == choice.region
                       ? recipe.LogicalScaffoldWeight
                       : 0) +
                   (recipe.FrontierNoise > 0
                       ? random.Next(0, recipe.FrontierNoise + 1)
                       : 0);
        }

        private static int[] BuildLogicalScaffold(
            int size,
            IReadOnlyList<CellPosition> seeds,
            DifficultyGenerationRecipe? recipe,
            int seed)
        {
            if (!recipe.HasValue ||
                recipe.Value.LogicalScaffoldWeight <= 0)
                return null;
            var random = new DeterministicRandom(
                DeterministicRandom.DeriveSeed(seed, 0x4C5346));
            var owners = new int[size * size];
            for (var cell = 0; cell < owners.Length; cell++)
                owners[cell] = random.Next(0, size);
            for (var region = 0; region < seeds.Count; region++)
            {
                var cat = seeds[region];
                owners[cat.Row * size + cat.Col] = region;
            }
            return owners;
        }

        private static bool TryGenerateConnectedScaffold(
            int size,
            IReadOnlyList<CellPosition> seeds,
            RegionStrategy strategy,
            int seed,
            int maxSteps,
            out int[] regions,
            out int steps)
        {
            regions = null;
            var working = new int[size * size];
            steps = 0;
            var random = new DeterministicRandom(
                DeterministicRandom.DeriveSeed(seed, 0x53434644));
            for (var cell = 0; cell < working.Length; cell++)
                working[cell] = random.Next(0, size);
            var protectedCells = new int[size];
            for (var region = 0; region < seeds.Count; region++)
            {
                protectedCells[region] =
                    seeds[region].Row * size + seeds[region].Col;
                working[protectedCells[region]] = region;
            }
            while (steps++ < maxSteps)
            {
                var stray = FindStrayComponents(
                    size, working, protectedCells);
                if (stray.Count == 0)
                {
                    regions = working;
                    return RegionTopology.AreAllRegionsConnected(
                        size, working, size);
                }
                var component = stray[random.Next(0, stray.Count)];
                var adjacentOwners = new List<int>();
                foreach (var cell in component)
                {
                    var row = cell / size;
                    var column = cell % size;
                    Add(row - 1, column);
                    Add(row + 1, column);
                    Add(row, column - 1);
                    Add(row, column + 1);

                    void Add(int otherRow, int otherColumn)
                    {
                        if (otherRow < 0 || otherRow >= size ||
                            otherColumn < 0 || otherColumn >= size)
                            return;
                        var owner = working[otherRow * size + otherColumn];
                        if (owner != working[cell] &&
                            !adjacentOwners.Contains(owner))
                            adjacentOwners.Add(owner);
                    }
                }
                if (adjacentOwners.Count == 0) return false;
                adjacentOwners.Sort();
                var targetOwner = ChooseScaffoldOwner(
                    size, working, component, adjacentOwners,
                    strategy, seeds, random);
                foreach (var cell in component)
                    working[cell] = targetOwner;
            }
            return false;
        }

        private static int ChooseScaffoldOwner(
            int size,
            IReadOnlyList<int> regions,
            IReadOnlyList<int> component,
            IReadOnlyList<int> owners,
            RegionStrategy strategy,
            IReadOnlyList<CellPosition> seeds,
            DeterministicRandom random)
        {
            var bestOwner = owners[0];
            var bestScore = int.MinValue;
            foreach (var owner in owners)
            {
                var count = 0;
                for (var cell = 0; cell < regions.Count; cell++)
                    if (regions[cell] == owner) count++;
                var contacts = 0;
                foreach (var cell in component)
                {
                    var row = cell / size;
                    var column = cell % size;
                    Count(row - 1, column);
                    Count(row + 1, column);
                    Count(row, column - 1);
                    Count(row, column + 1);

                    void Count(int otherRow, int otherColumn)
                    {
                        if (otherRow >= 0 && otherRow < size &&
                            otherColumn >= 0 && otherColumn < size &&
                            regions[otherRow * size + otherColumn] == owner)
                            contacts++;
                    }
                }
                var first = component[0];
                var firstRow = first / size;
                var firstColumn = first % size;
                var seed = seeds[owner];
                var directional = firstRow == seed.Row ||
                                  firstColumn == seed.Col
                    ? 100
                    : -Math.Abs(firstRow - seed.Row) -
                      Math.Abs(firstColumn - seed.Col);
                var score = strategy switch
                {
                    RegionStrategy.Balanced => -count * 100 + contacts,
                    RegionStrategy.Compact => contacts * 100 - count,
                    RegionStrategy.Directional => directional * 10 - count,
                    RegionStrategy.Mixed =>
                        contacts * 17 - count + random.Next(0, 7),
                    _ => random.Next(0, 101)
                };
                if (score > bestScore)
                {
                    bestScore = score;
                    bestOwner = owner;
                }
            }
            return bestOwner;
        }

        private static List<List<int>> FindStrayComponents(
            int size,
            IReadOnlyList<int> regions,
            IReadOnlyList<int> protectedCells)
        {
            var result = new List<List<int>>();
            var visited = new bool[regions.Count];
            for (var start = 0; start < regions.Count; start++)
            {
                if (visited[start]) continue;
                var owner = regions[start];
                var component = new List<int>();
                var queue = new Queue<int>();
                queue.Enqueue(start);
                visited[start] = true;
                while (queue.Count > 0)
                {
                    var cell = queue.Dequeue();
                    component.Add(cell);
                    var row = cell / size;
                    var column = cell % size;
                    Add(row - 1, column);
                    Add(row + 1, column);
                    Add(row, column - 1);
                    Add(row, column + 1);

                    void Add(int otherRow, int otherColumn)
                    {
                        if (otherRow < 0 || otherRow >= size ||
                            otherColumn < 0 || otherColumn >= size)
                            return;
                        var next = otherRow * size + otherColumn;
                        if (visited[next] || regions[next] != owner) return;
                        visited[next] = true;
                        queue.Enqueue(next);
                    }
                }
                if (!component.Contains(protectedCells[owner]))
                    result.Add(component);
            }
            return result;
        }

        private static int CountNeighbors(int size, int[] regions, int cell, int region)
        {
            var row = cell / size; var col = cell % size; var count = 0;
            if (row > 0 && regions[cell - size] == region) count++;
            if (row + 1 < size && regions[cell + size] == region) count++;
            if (col > 0 && regions[cell - 1] == region) count++;
            if (col + 1 < size && regions[cell + 1] == region) count++;
            return count;
        }

        private static bool ShouldPermitGuidedOverride(
            RegionConstructionState state,
            DifficultyRank tier,
            int size)
        {
            if (state.NextAssignmentIsProbeCheckpoint) return true;
            if (tier == DifficultyRank.R3)
                return state.AssignedCellCount % Math.Max(4, size / 2) == 0;
            if (tier == DifficultyRank.R4)
                return state.AssignedCellCount % Math.Max(3, size / 3) == 0;
            return false;
        }
    }
}
