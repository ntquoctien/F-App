using System;
using System.Globalization;
using System.IO;

namespace Meowdoku.Generation
{
    public enum LevelExportIdentityVersion
    {
        ProductionIdentityV1 = 1
    }

    public enum DisplayNameRegenerationPolicy
    {
        PreserveExisting = 0,
        ResetToDefault = 1,
        ExplicitValue = 2
    }

    public enum LevelIdentityScope
    {
        Manual = 0,
        ProductionGenerated = 1,
        AcceptanceFixture = 2,
        Unknown = 3
    }

    public enum LevelIdentityFailureCode
    {
        None = 0,
        InvalidLevelIndex,
        InvalidLevelId,
        EmptyLevelId,
        DuplicateLevelId,
        CaseInsensitiveLevelIdCollision,
        InvalidAssetFileName,
        InvalidObjectName,
        InvalidAssetPath,
        InvalidDisplayName,
        LevelIdentityMismatch,
        RoundTripIdentityMismatch,
        AssetAlreadyExists
    }

    public sealed class LevelIdentityException : InvalidOperationException
    {
        public LevelIdentityFailureCode Code { get; }

        public LevelIdentityException(
            LevelIdentityFailureCode code,
            string message) : base(message)
        {
            Code = code;
        }
    }

    public sealed class ExistingLevelIdentity
    {
        public string AssetPath { get; }
        public string ObjectName { get; }
        public string LevelId { get; }
        public string DisplayName { get; }
        public string AssetGuid { get; }

        public ExistingLevelIdentity(
            string assetPath,
            string objectName,
            string levelId,
            string displayName,
            string assetGuid = null)
        {
            AssetPath = LevelExportIdentityFactory.NormalizeAssetPath(assetPath);
            ObjectName = objectName ?? string.Empty;
            LevelId = levelId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            AssetGuid = assetGuid ?? string.Empty;
        }
    }

    public sealed class LevelExportIdentity
    {
        public int LevelIndex { get; }
        public string AssetFileName { get; }
        public string AssetPath { get; }
        public string ObjectName { get; }
        public string LevelId { get; }
        public string DisplayName { get; }
        public string DefaultDisplayName { get; }
        public bool IsExistingAsset { get; }
        public bool PreserveExistingDisplayName =>
            RegenerationPolicy ==
            DisplayNameRegenerationPolicy.PreserveExisting;
        public DisplayNameRegenerationPolicy RegenerationPolicy { get; }
        public LevelExportIdentityVersion Version { get; }

        internal LevelExportIdentity(
            int levelIndex,
            string assetFileName,
            string assetPath,
            string objectName,
            string levelId,
            string displayName,
            string defaultDisplayName,
            bool isExistingAsset,
            DisplayNameRegenerationPolicy regenerationPolicy)
        {
            LevelIndex = levelIndex;
            AssetFileName = assetFileName;
            AssetPath = assetPath;
            ObjectName = objectName;
            LevelId = levelId;
            DisplayName = displayName;
            DefaultDisplayName = defaultDisplayName;
            IsExistingAsset = isExistingAsset;
            RegenerationPolicy = regenerationPolicy;
            Version = LevelExportIdentityVersion.ProductionIdentityV1;
        }
    }

    public static class LevelExportIdentityFactory
    {
        public const string AssetNamePrefix = "Level_";
        public const string LevelIdPrefix = "level_";
        public const string LegacyAssetNamePrefix = "Generated_Level_";
        public const string LegacyLevelIdPrefix = "generated_level_";
        public const string AssetExtension = ".asset";
        public const int MinimumIndexDigits = 3;

        public static LevelExportIdentity PreviewIdentity(
            int levelIndex,
            string outputFolder) =>
            Resolve(levelIndex, outputFolder, null,
                DisplayNameRegenerationPolicy.ResetToDefault);

        public static LevelExportIdentity Resolve(
            int levelIndex,
            string outputFolder,
            ExistingLevelIdentity existingIdentity = null,
            DisplayNameRegenerationPolicy regenerationPolicy =
                DisplayNameRegenerationPolicy.PreserveExisting,
            string explicitDisplayName = null)
        {
            if (levelIndex <= 0)
                throw new LevelIdentityException(
                    LevelIdentityFailureCode.InvalidLevelIndex,
                    "Production level index must be positive.");

            var folder = NormalizeOutputFolder(outputFolder);
            if (string.IsNullOrWhiteSpace(folder) ||
                !folder.StartsWith("Assets/", StringComparison.Ordinal))
                throw new LevelIdentityException(
                    LevelIdentityFailureCode.InvalidAssetPath,
                    "Production output folder must be a project-relative Assets path.");

            var legacyExisting = existingIdentity != null &&
                IsLegacyIdentity(levelIndex,
                    Path.GetFileName(existingIdentity.AssetPath),
                    existingIdentity.ObjectName, existingIdentity.LevelId);
            var assetFileName = legacyExisting
                ? Path.GetFileName(existingIdentity.AssetPath)
                : BuildAssetFileName(levelIndex);
            var assetPath = legacyExisting
                ? existingIdentity.AssetPath
                : folder + "/" + assetFileName;
            var objectName = legacyExisting
                ? existingIdentity.ObjectName
                : BuildObjectName(levelIndex);
            var expectedLevelId = legacyExisting
                ? existingIdentity.LevelId
                : BuildLevelId(levelIndex);
            var defaultDisplayName = BuildDefaultDisplayName(levelIndex);

            if (existingIdentity != null)
            {
                if (!string.Equals(existingIdentity.AssetPath, assetPath,
                        StringComparison.Ordinal) ||
                    !string.Equals(existingIdentity.ObjectName, objectName,
                        StringComparison.Ordinal) ||
                    !string.Equals(existingIdentity.LevelId, expectedLevelId,
                        StringComparison.Ordinal))
                    throw new LevelIdentityException(
                        LevelIdentityFailureCode.LevelIdentityMismatch,
                        $"Existing asset identity does not match production level {levelIndex}: " +
                        $"path='{existingIdentity.AssetPath}', object='{existingIdentity.ObjectName}', " +
                        $"levelId='{existingIdentity.LevelId}'.");
            }

            string displayName;
            switch (regenerationPolicy)
            {
                case DisplayNameRegenerationPolicy.PreserveExisting:
                    displayName = existingIdentity != null
                        ? existingIdentity.DisplayName
                        : defaultDisplayName;
                    break;
                case DisplayNameRegenerationPolicy.ResetToDefault:
                    displayName = defaultDisplayName;
                    break;
                case DisplayNameRegenerationPolicy.ExplicitValue:
                    displayName = explicitDisplayName;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(regenerationPolicy), regenerationPolicy, null);
            }

            var identity = new LevelExportIdentity(
                levelIndex, assetFileName, assetPath, objectName,
                existingIdentity?.LevelId ?? expectedLevelId,
                displayName, defaultDisplayName,
                existingIdentity != null, regenerationPolicy);
            var validation = LevelIdentityValidator.Validate(identity);
            if (!validation.IsValid)
                throw new LevelIdentityException(
                    validation.FirstCode,
                    validation.ToString());
            return identity;
        }

        public static string BuildObjectName(int levelIndex) =>
            AssetNamePrefix + FormatIndex(levelIndex);

        public static string BuildAssetFileName(int levelIndex) =>
            BuildObjectName(levelIndex) + AssetExtension;

        public static string BuildLegacyAssetFileName(int levelIndex)
        {
            EnsurePositive(levelIndex);
            return LegacyAssetNamePrefix + FormatIndex(levelIndex) +
                   AssetExtension;
        }

        public static string BuildLevelId(int levelIndex) =>
            LevelIdPrefix + FormatIndex(levelIndex);

        public static string BuildDefaultDisplayName(int levelIndex)
        {
            EnsurePositive(levelIndex);
            return "Level " + levelIndex.ToString(CultureInfo.InvariantCulture);
        }

        public static bool TryParseAssetFileName(
            string fileName,
            out int levelIndex)
        {
            levelIndex = 0;
            if (string.IsNullOrWhiteSpace(fileName) ||
                !fileName.EndsWith(AssetExtension,
                    StringComparison.OrdinalIgnoreCase)) return false;
            var stem = fileName.Substring(
                0, fileName.Length - AssetExtension.Length);
            var prefix = stem.StartsWith(AssetNamePrefix,
                    StringComparison.OrdinalIgnoreCase)
                ? AssetNamePrefix
                : stem.StartsWith(LegacyAssetNamePrefix,
                    StringComparison.OrdinalIgnoreCase)
                    ? LegacyAssetNamePrefix
                    : null;
            if (prefix == null) return false;
            var digits = stem.Substring(prefix.Length);
            return digits.Length >= MinimumIndexDigits &&
                   int.TryParse(digits, NumberStyles.None,
                       CultureInfo.InvariantCulture, out levelIndex) &&
                   levelIndex > 0;
        }

        public static bool IsCanonicalAssetFileName(
            string fileName,
            int levelIndex) => string.Equals(
            fileName, BuildAssetFileName(levelIndex),
            StringComparison.Ordinal);

        public static bool IsLegacyIdentity(
            int levelIndex,
            string assetFileName,
            string objectName,
            string levelId)
        {
            if (levelIndex <= 0) return false;
            var digits = FormatIndex(levelIndex);
            return string.Equals(assetFileName,
                       LegacyAssetNamePrefix + digits + AssetExtension,
                       StringComparison.Ordinal) &&
                   string.Equals(objectName,
                       LegacyAssetNamePrefix + digits,
                       StringComparison.Ordinal) &&
                   string.Equals(levelId,
                       LegacyLevelIdPrefix + digits,
                       StringComparison.Ordinal);
        }

        public static string NormalizeOutputFolder(string outputFolder) =>
            NormalizeAssetPath(outputFolder).TrimEnd('/');

        public static string NormalizeAssetPath(string assetPath) =>
            (assetPath ?? string.Empty).Trim().Replace('\\', '/');

        private static string FormatIndex(int levelIndex)
        {
            EnsurePositive(levelIndex);
            return levelIndex.ToString("D" + MinimumIndexDigits,
                CultureInfo.InvariantCulture);
        }

        private static void EnsurePositive(int levelIndex)
        {
            if (levelIndex <= 0)
                throw new LevelIdentityException(
                    LevelIdentityFailureCode.InvalidLevelIndex,
                    "Production level index must be positive.");
        }
    }
}
