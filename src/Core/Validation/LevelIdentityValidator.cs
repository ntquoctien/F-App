using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Meowdoku.Generation
{
    public sealed class LevelIdentityDiagnostic
    {
        public LevelIdentityFailureCode Code { get; }
        public string AssetPath { get; }
        public string Detail { get; }

        public LevelIdentityDiagnostic(
            LevelIdentityFailureCode code,
            string assetPath,
            string detail)
        {
            Code = code;
            AssetPath = assetPath ?? string.Empty;
            Detail = detail ?? string.Empty;
        }

        public override string ToString() =>
            string.IsNullOrEmpty(AssetPath)
                ? $"{Code}: {Detail}"
                : $"{Code} [{AssetPath}]: {Detail}";
    }

    public sealed class LevelIdentityValidationResult
    {
        private readonly List<LevelIdentityDiagnostic> diagnostics = new();
        public IReadOnlyList<LevelIdentityDiagnostic> Diagnostics => diagnostics;
        public bool IsValid => diagnostics.Count == 0;
        public LevelIdentityFailureCode FirstCode => IsValid
            ? LevelIdentityFailureCode.None
            : diagnostics[0].Code;

        public void Add(
            LevelIdentityFailureCode code,
            string path,
            string detail) =>
            diagnostics.Add(new LevelIdentityDiagnostic(code, path, detail));

        public override string ToString()
        {
            var builder = new StringBuilder();
            for (var i = 0; i < diagnostics.Count; i++)
            {
                if (i > 0) builder.Append(" | ");
                builder.Append(diagnostics[i]);
            }
            return builder.ToString();
        }
    }

    public sealed class LevelIdentityRecord
    {
        public LevelIdentityScope Scope { get; }
        public int LevelIndex { get; }
        public string AssetPath { get; }
        public string AssetFileName { get; }
        public string ObjectName { get; }
        public string LevelId { get; }
        public string DisplayName { get; }

        public LevelIdentityRecord(
            LevelIdentityScope scope,
            int levelIndex,
            string assetPath,
            string objectName,
            string levelId,
            string displayName)
        {
            Scope = scope;
            LevelIndex = levelIndex;
            AssetPath = LevelExportIdentityFactory.NormalizeAssetPath(assetPath);
            AssetFileName = Path.GetFileName(AssetPath) ?? string.Empty;
            ObjectName = objectName ?? string.Empty;
            LevelId = levelId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
        }
    }

    public static class LevelIdentityValidator
    {
        public static LevelIdentityValidationResult Validate(
            LevelExportIdentity identity)
        {
            var result = new LevelIdentityValidationResult();
            if (identity == null)
            {
                result.Add(LevelIdentityFailureCode.LevelIdentityMismatch,
                    string.Empty, "Identity is null.");
                return result;
            }
            if (identity.LevelIndex <= 0)
                result.Add(LevelIdentityFailureCode.InvalidLevelIndex,
                    identity.AssetPath, "Level index must be positive.");
            if (string.IsNullOrWhiteSpace(identity.LevelId))
                result.Add(LevelIdentityFailureCode.EmptyLevelId,
                    identity.AssetPath, "Level ID is empty.");
            if (string.IsNullOrWhiteSpace(identity.DisplayName))
                result.Add(LevelIdentityFailureCode.InvalidDisplayName,
                    identity.AssetPath, "Display name is empty.");

            if (identity.LevelIndex > 0)
            {
                if (identity.IsExistingAsset &&
                    LevelExportIdentityFactory.IsLegacyIdentity(
                        identity.LevelIndex, identity.AssetFileName,
                        identity.ObjectName, identity.LevelId))
                {
                    var legacySuffix = "/" + identity.AssetFileName;
                    if (string.IsNullOrWhiteSpace(identity.AssetPath) ||
                        !identity.AssetPath.StartsWith("Assets/",
                            StringComparison.Ordinal) ||
                        !identity.AssetPath.EndsWith(legacySuffix,
                            StringComparison.Ordinal))
                        result.Add(LevelIdentityFailureCode.InvalidAssetPath,
                            identity.AssetPath,
                            "Legacy asset path does not match its filename.");
                    return result;
                }
                Compare(result, LevelIdentityFailureCode.InvalidAssetFileName,
                    identity.AssetPath, identity.AssetFileName,
                    LevelExportIdentityFactory.BuildAssetFileName(
                        identity.LevelIndex), "asset filename");
                Compare(result, LevelIdentityFailureCode.InvalidObjectName,
                    identity.AssetPath, identity.ObjectName,
                    LevelExportIdentityFactory.BuildObjectName(
                        identity.LevelIndex), "object name");
                Compare(result, LevelIdentityFailureCode.InvalidLevelId,
                    identity.AssetPath, identity.LevelId,
                    LevelExportIdentityFactory.BuildLevelId(
                        identity.LevelIndex), "level ID");
                var expectedSuffix = "/" + identity.AssetFileName;
                if (string.IsNullOrWhiteSpace(identity.AssetPath) ||
                    !identity.AssetPath.StartsWith("Assets/",
                        StringComparison.Ordinal) ||
                    !identity.AssetPath.EndsWith(expectedSuffix,
                        StringComparison.Ordinal))
                    result.Add(LevelIdentityFailureCode.InvalidAssetPath,
                        identity.AssetPath,
                        "Asset path must be project-relative and end with the expected filename.");
            }
            return result;
        }

        public static LevelIdentityValidationResult ValidateRepository(
            IEnumerable<LevelIdentityRecord> source)
        {
            var result = new LevelIdentityValidationResult();
            var records = source?.Where(value => value != null).ToList() ??
                          new List<LevelIdentityRecord>();

            foreach (var record in records)
            {
                if (string.IsNullOrWhiteSpace(record.LevelId))
                    result.Add(LevelIdentityFailureCode.EmptyLevelId,
                        record.AssetPath, "Level ID is empty.");
                if (string.IsNullOrWhiteSpace(record.DisplayName))
                    result.Add(LevelIdentityFailureCode.InvalidDisplayName,
                        record.AssetPath, "Display name is empty.");
                if (record.Scope != LevelIdentityScope.ProductionGenerated)
                    continue;
                if (record.LevelIndex <= 0)
                {
                    result.Add(LevelIdentityFailureCode.InvalidLevelIndex,
                        record.AssetPath,
                        "Production level index could not be resolved.");
                    continue;
                }
                if (LevelExportIdentityFactory.IsLegacyIdentity(
                        record.LevelIndex, record.AssetFileName,
                        record.ObjectName, record.LevelId))
                    continue;
                Compare(result,
                    LevelIdentityFailureCode.InvalidAssetFileName,
                    record.AssetPath, record.AssetFileName,
                    LevelExportIdentityFactory.BuildAssetFileName(
                        record.LevelIndex), "asset filename");
                Compare(result, LevelIdentityFailureCode.InvalidObjectName,
                    record.AssetPath, record.ObjectName,
                    LevelExportIdentityFactory.BuildObjectName(
                        record.LevelIndex), "object name");
                Compare(result, LevelIdentityFailureCode.InvalidLevelId,
                    record.AssetPath, record.LevelId,
                    LevelExportIdentityFactory.BuildLevelId(
                        record.LevelIndex), "level ID");
            }

            foreach (var group in records
                         .Where(value => !string.IsNullOrWhiteSpace(value.LevelId))
                         .GroupBy(value => value.LevelId, StringComparer.Ordinal)
                         .Where(value => value.Count() > 1))
                foreach (var record in group)
                    result.Add(LevelIdentityFailureCode.DuplicateLevelId,
                        record.AssetPath, $"Duplicate level ID '{group.Key}'.");

            foreach (var group in records
                         .Where(value => !string.IsNullOrWhiteSpace(value.LevelId))
                         .GroupBy(value => value.LevelId,
                             StringComparer.OrdinalIgnoreCase)
                         .Where(value => value.Select(item => item.LevelId)
                             .Distinct(StringComparer.Ordinal).Count() > 1))
                foreach (var record in group)
                    result.Add(
                        LevelIdentityFailureCode.CaseInsensitiveLevelIdCollision,
                        record.AssetPath,
                        $"Case-insensitive level ID collision '{group.Key}'.");

            foreach (var group in records
                         .Where(value => value.Scope ==
                                         LevelIdentityScope.ProductionGenerated &&
                                         value.LevelIndex > 0)
                         .GroupBy(value => value.LevelIndex)
                         .Where(value => value.Count() > 1))
                foreach (var record in group)
                    result.Add(LevelIdentityFailureCode.LevelIdentityMismatch,
                        record.AssetPath,
                        $"Production level index {group.Key} maps to multiple assets.");
            return result;
        }

        private static void Compare(
            LevelIdentityValidationResult result,
            LevelIdentityFailureCode code,
            string path,
            string actual,
            string expected,
            string label)
        {
            if (!string.Equals(actual, expected, StringComparison.Ordinal))
                result.Add(code, path,
                    $"Invalid {label}: expected '{expected}', found '{actual}'.");
        }
    }
}
