namespace Meowdoku.Generation
{
    public sealed class TargetSolutionProbe
    {
        private readonly int requiredSamples;
        public int Samples { get; private set; }
        public int FarSamples { get; private set; }
        public int ImprovingRepairs { get; private set; }
        public int MinimumObservedCount { get; private set; } = int.MaxValue;

        public TargetSolutionProbe(int requiredSamples)
        {
            this.requiredSamples = requiredSamples;
        }

        public void Observe(SolutionCountResult result)
        {
            Samples++;
            if (result?.Status == SolutionCountStatus.Multiple)
            {
                MinimumObservedCount = System.Math.Min(
                    MinimumObservedCount, result.SolutionCount);
                if (result.SolutionCount >= 11) FarSamples++;
            }
        }

        public void ObserveRepair(RepairProgress progress)
        {
            if (progress == RepairProgress.Improved ||
                progress == RepairProgress.UniqueReached)
                ImprovingRepairs++;
        }

        // Conservative: several independent far samples and no evidence that
        // the repair operator can improve this target solution.
        public bool IsLowPotential =>
            Samples >= requiredSamples &&
            FarSamples == Samples &&
            ImprovingRepairs == 0;
    }

    public static class AdaptiveRepairBudgetPolicy
    {
        public static int ForUniqueness(
            SolutionCountResult count,
            int configuredMaximum)
        {
            if (configuredMaximum <= 0 || count == null ||
                count.Status != SolutionCountStatus.Multiple)
                return 0;
            if (count.SolutionCount == 2) return configuredMaximum;
            if (count.SolutionCount <= 5)
                return configuredMaximum;
            if (count.SolutionCount <= 10)
                return System.Math.Min(configuredMaximum, 4);
            // E15/E16 showed that a single edit is often insufficient to
            // expose measurable progress when the bounded count is capped.
            // Three remains substantially cheaper than the full budget while
            // allowing a short evidence-backed repair chain.
            return System.Math.Min(configuredMaximum, 3);
        }

        public static int ForDifficulty(
            HumanSolveResult solve,
            GenerationRequest request,
            int configuredMaximum)
        {
            if (configuredMaximum <= 0 || solve == null || request == null ||
                solve.Status != HumanSolveStatus.Solved)
                return 0;
            var target = request.DifficultyMatchMode == DifficultyMatchMode.Range
                ? solve.ActualDifficulty < request.MinimumDifficulty
                    ? request.MinimumDifficulty
                    : request.MaximumDifficulty
                : request.TargetDifficulty;
            var distance = System.Math.Abs(
                (int)target - (int)solve.ActualDifficulty);
            if (distance <= 1) return configuredMaximum;
            if (distance == 2) return System.Math.Min(configuredMaximum, 2);
            return System.Math.Min(configuredMaximum, 1);
        }
    }
}
