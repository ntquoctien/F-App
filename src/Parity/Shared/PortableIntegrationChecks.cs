using System;
using System.Collections.Generic;
using System.IO;
using Meowdoku.Generation;

namespace Meowdoku.Generation.Parity
{
    public static class PortableIntegrationChecks
    {
        public static void VerifyQuality(string folder)
        {
            var records = new List<object>();
            for (var size = 6; size <= 12; size++)
            for (var seed = 0; seed < 100; seed++)
            {
                var random = new DeterministicRandom(seed);
                var regions = new int[size * size];
                for (var i = 0; i < regions.Length; i++) regions[i] = i < size ? i : random.Next(0, size);
                var result = LevelQualityEvaluator.Evaluate(size, regions, null, seed % 2 == 0);
                records.Add(new { Size = size, Seed = seed, result.QualityScore, result.RegionShapeScore, result.DiversityScore });
            }
            if (StableSnapshot.Serialize(records) != File.ReadAllText(Path.Combine(folder, "quality.baseline.json")))
                throw new InvalidOperationException("Quality intermediate precision differs from original Mono implementation.");
        }

        public static void VerifyPlans(string folder)
        {
            var results = new List<object>();
            foreach (var count in new[] { 17, 50, 1000 })
            foreach (var weighted in new[] { false, true })
            {
                var settings = new PortablePlanSettings
                {
                    StartLevelIndex = 880000, LevelCount = count,
                    SizeMode = weighted ? ProductionDistributionMode.Weighted : ProductionDistributionMode.Fixed,
                    DifficultyMode = weighted ? ProductionDistributionMode.Weighted : ProductionDistributionMode.Fixed
                };
                results.Add(new { Count = count, Weighted = weighted, Rows = PortableProductionPlanner.Build(settings) });
            }
            if (StableSnapshot.Serialize(results) != File.ReadAllText(Path.Combine(folder, "plans.baseline.json")))
                throw new InvalidOperationException("Fixed/Weighted plans differ from pre-extraction Unity baseline.");
        }

        public static void VerifyInputs()
        {
            var signatures = new HashSet<string>();
            var usage = new LogicBlueprintFamilyUsageState();
            for (var order = 0; order < 8; order++)
            {
                var seed = order == 0 ? 20260907 : DeterministicRandom.DeriveSeed(20260907, order);
                var size = 7 + order % 2;
                var input = new ProductionGenerationInput(size, DifficultyRank.R4, seed, 0, order, signatures, usage);
                var frozen = StableSnapshot.Serialize(input);
                var referenceUsage = usage.Snapshot();
                var reference = ParityCorpus.NewSearch(size, DifficultyRank.R4, seed, signatures, referenceUsage);
                var search = input.CreateSearch(out usage);
                while (!reference.IsFinished) reference.Step(2);
                while (!search.IsFinished) search.Step(2);
                if (StableSnapshot.Serialize(reference.Result) != StableSnapshot.Serialize(search.Result) ||
                    StableSnapshot.Serialize(referenceUsage) != StableSnapshot.Serialize(usage))
                    throw new InvalidOperationException("Production request adapter changed generation/state.");
                if (StableSnapshot.Serialize(input) != frozen)
                    throw new InvalidOperationException("Search mutated captured input.");
                if (search.Result.Success) signatures.Add(search.Result.Signature);
                input.FamilyState.RecordDuplicate("must-not-mutate-snapshot");
                if (StableSnapshot.Serialize(input) != frozen)
                    throw new InvalidOperationException("Input leaked mutable family state.");
            }
        }
    }
}
