using System;

namespace Meowdoku.Generation
{
    /// <summary>
    /// One authoritative difficulty vocabulary for production R1-R4 levels.
    /// DifficultyRank remains the serialized/logical value; Vietnamese names
    /// are presentation only. The SDK compatibility bucket is deliberately
    /// separate because the immutable SDK exposes only three values.
    /// </summary>
    public static class LevelDifficultyScale
    {
        public static readonly DifficultyRank[] ProductionRanks =
        {
            DifficultyRank.R1,
            DifficultyRank.R2,
            DifficultyRank.R3,
            DifficultyRank.R4
        };

        public static string VietnameseName(DifficultyRank rank) => rank switch
        {
            DifficultyRank.R1 => "Siêu dễ",
            DifficultyRank.R2 => "Dễ",
            DifficultyRank.R3 => "Trung bình",
            DifficultyRank.R4 => "Khó",
            DifficultyRank.R5 => "Siêu khó",
            _ => "Không rõ"
        };

        public static string DisplayName(DifficultyRank rank) =>
            $"{rank} - {VietnameseName(rank)}";

        public static string EnglishName(DifficultyRank rank) => rank switch
        {
            DifficultyRank.R1 => "Super Easy",
            DifficultyRank.R2 => "Easy",
            DifficultyRank.R3 => "Medium",
            DifficultyRank.R4 => "Hard",
            DifficultyRank.R5 => "Super Hard",
            _ => "Unknown"
        };

        public static string EnglishDisplayName(DifficultyRank rank) =>
            $"{rank} - {EnglishName(rank)}";

        public static DifficultyTag ToTag(DifficultyRank rank) => rank switch
        {
            DifficultyRank.R1 => DifficultyTag.SuperEasy,
            DifficultyRank.R2 => DifficultyTag.Easy,
            DifficultyRank.R3 => DifficultyTag.Medium,
            DifficultyRank.R4 => DifficultyTag.Hard,
            DifficultyRank.R5 => DifficultyTag.SuperHard,
            _ => throw new ArgumentOutOfRangeException(nameof(rank), rank, null)
        };

        public static DifficultyRank FromTag(DifficultyTag tag) => tag switch
        {
            DifficultyTag.SuperEasy => DifficultyRank.R1,
            DifficultyTag.Easy => DifficultyRank.R2,
            DifficultyTag.Medium => DifficultyRank.R3,
            DifficultyTag.Hard => DifficultyRank.R4,
            DifficultyTag.SuperHard => DifficultyRank.R5,
            _ => throw new ArgumentOutOfRangeException(nameof(tag), tag, null)
        };

        public static SdkDifficultyTarget ToSdkCompatibility(
            DifficultyRank rank) => rank switch
        {
            DifficultyRank.R1 => SdkDifficultyTarget.Easy,
            DifficultyRank.R2 => SdkDifficultyTarget.Easy,
            DifficultyRank.R3 => SdkDifficultyTarget.Hard,
            DifficultyRank.R4 => SdkDifficultyTarget.Hard,
            DifficultyRank.R5 => SdkDifficultyTarget.SuperHard,
            _ => throw new ArgumentOutOfRangeException(nameof(rank), rank, null)
        };

        public static int DefaultTimerSeconds(DifficultyRank rank) => rank switch
        {
            DifficultyRank.R1 => 300,
            DifficultyRank.R2 => 270,
            DifficultyRank.R3 => 240,
            DifficultyRank.R4 => 210,
            DifficultyRank.R5 => 180,
            _ => throw new ArgumentOutOfRangeException(nameof(rank), rank, null)
        };
    }
}
