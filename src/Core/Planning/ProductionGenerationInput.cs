using System;
using System.Collections.Generic;
using System.Linq;

namespace Meowdoku.Generation
{
    // A request captures repository/diversity state before search mutates it.
    // RequestOrder is provenance: execute requests sequentially in that order.
    public sealed class ProductionGenerationInput
    {
        private readonly LogicBlueprintFamilyUsageState familyState;
        public int BoardSize { get; }
        public DifficultyRank TargetDifficulty { get; }
        public int Seed { get; }
        public int LevelIndex { get; }
        public int RequestOrder { get; }
        public LogicFirstSearchBudget SearchBudget { get; }
        public GenerationSolverBudgets SolverBudgets { get; }
        public float MinimumQuality { get; }
        public float MinimumShape { get; }
        public string BlueprintLibraryVersion { get; }
        public IReadOnlyList<string> ExistingSignatures { get; }
        public LogicBlueprintFamilyUsageState FamilyState => familyState.Snapshot();

        public ProductionGenerationInput(int size, DifficultyRank tier, int seed,
            int levelIndex, int requestOrder, IEnumerable<string> signatures = null,
            LogicBlueprintFamilyUsageState usage = null)
        {
            BoardSize = size; TargetDifficulty = tier; Seed = seed;
            LevelIndex = levelIndex; RequestOrder = requestOrder;
            SearchBudget = LogicFirstSearchBudget.Default(size);
            var limits = new SolverLimits(4000000, size);
            SolverBudgets = new GenerationSolverBudgets(limits, limits, limits,
                new HumanSolverBudgetProfile(4000000, 4000000, 4000000, 2048, 2));
            MinimumQuality = .35f; MinimumShape = .20f;
            BlueprintLibraryVersion = LogicBlueprintFamilyRegistry.LibraryVersion;
            ExistingSignatures = Array.AsReadOnly((signatures ?? Array.Empty<string>())
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).ToArray());
            familyState = (usage ?? new LogicBlueprintFamilyUsageState()).Snapshot();
        }

        public LogicFirstGenerationSearch CreateSearch(out LogicBlueprintFamilyUsageState outputState)
        {
            outputState = familyState.Snapshot();
            return new LogicFirstGenerationSearch(BoardSize, TargetDifficulty, Seed,
                SearchBudget, SolverBudgets, MinimumQuality, MinimumShape,
                new HashSet<string>(ExistingSignatures, StringComparer.Ordinal), LevelIndex, outputState);
        }
    }
}
