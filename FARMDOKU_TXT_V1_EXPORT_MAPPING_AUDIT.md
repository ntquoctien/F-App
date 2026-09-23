# Farmdoku TXT V1 Export Mapping Audit

## 1. Executive Summary

Manual and Auto completed levels have all nine V1 fields available. The standalone EXE now exports them through the common `LevelTxtV1Mapper`/`LevelTxtV1Serializer` pipeline. Auto owns persisted per-level `AutoRegionDisplayColors`; `LevelDocument.GetRegionDisplayColors()` exposes the completed source without exporter-time palette selection.

`FARMDOKU_LEVEL_TXT_FORMAT_V1.md` is the contract used for this audit. `formatVersion: 1` is envelope metadata, not current `LevelDocument` state.

## 2. Files Inspected

- `FARMDOKU_LEVEL_TXT_FORMAT_V1.md`
- `src/App/Documents/LevelDocument.cs`
- `src/App/Documents/DocumentCodec.cs`
- `src/App/Documents/ManualSnapshots.cs`
- `src/App/Documents/CoreSnapshots.cs`
- `src/App/Application/DocumentRepository.cs`
- `src/App/Application/ManualDesigner.cs`
- `src/Core/Models/LevelPrimitives.cs`
- `src/Core/Models/LevelExportIdentity.cs`

## 3. TXT V1 Required Fields

V1 requires all nine fields, including a canonical `regionDisplayColors` array indexed by contiguous Region ID. The file name is not identity; coordinates use exact `Row` and `Col` names and are zero-based. V1 accepts difficulty integers 1 through 5; the current EXE production policy validates/emits only R1 through R4.

## 4. Auto Mapping

`LevelDocument.Create` stores Auto generation evidence in `LevelDocument.Result` as `LogicFirstGenerationResultSnapshot` (`LevelDocument.cs`, `Create`). The common completed data is `Result.Data`, exposed by `LevelDocument.GetData()` when `AuthoringSource == Auto`.

`GeneratedLevelDataSnapshot` (`CoreSnapshots.cs`) supplies `BoardSize`, `RegionIds`, `SolutionCats`, `InitialCats`, and `ActualDifficulty`/`DifficultyRank`. `LevelDocument.ValidateAuto` validates completed Auto data, including contiguous Region IDs, square board dimensions, non-null coordinates, and actual difficulty R1--R4.

`LevelDocument.AutoRegionDisplayColors` owns Auto level colors. `LevelDocument.Create` assigns the canonical built-in defaults once, and `LevelDocument.ValidateAuto` validates them.

## 5. Manual Completed Mapping

`ManualLevelDocumentMapper.CreateCandidate` (`ManualDesigner.cs`) creates a completed Manual `LevelDocument` with `ManualCompletionStatus.Complete`, projects checked `GeneratedLevelData` into `ManualEvidence.Data`, and copies normalized draft colors to `ManualEvidence.RegionDisplayColors`.

`LevelDocument.GetData()` returns `ManualEvidence.Data` for a completed Manual document. `LevelDocument.ValidateManual` validates its board data, contiguous Region IDs, `ManualEvidence.RegionDisplayColors.Count == N`, and canonical uppercase `#RRGGBBAA` colors.

`ManualDraft.RegionDisplayColors` is editable state only. `CustomRegionColors` is not in any inspected completed-level object and is outside V1 by contract.

## 6. Auto Region Color Audit

| Question | Finding |
|---|---|
| Does Auto persist `RegionDisplayColors`? | Yes, as `LevelDocument.AutoRegionDisplayColors`. |
| Owning Auto field/object? | `LevelDocument.AutoRegionDisplayColors` (`List<string>`). |
| Assignment/canonical/count/index mapping? | `LevelDocument.Create` assigns `DefaultRegionColor(i)` for every `i` in `0..N-1`; validation requires canonical colors and count N. |
| Deterministic and preserved after reopen? | Yes; it is serialized by `DocumentCodec` and covered by repository-reopen tests. |
| Display-only fallback? | `ManualLevelDraft.FromDocument` fallback remains an editor-copy behavior, but normal Auto level data now owns persisted colors. |

`CustomRegionColors` remains excluded from level data. Legacy Auto schema-v4 documents missing this field migrate once to explicit `DefaultRegionColor(i)` values before validation.

## 7. Board / Region Mapping

For both completed sources, `LevelDocument.GetData()` yields `GeneratedLevelDataSnapshot`:

- `BoardSize`: `BoardDimensionsSnapshot` with integer `x` and `y`; V1 maps them directly (`x` width/columns, `y` height/rows).
- `RegionIds`: `List<int>`, passed unchanged. Core/document usage indexes cells as `row * size + col`; V1 specifies the same row-major sequence.
- Completed Auto and Manual evidence are validated by `LevelDocument.ValidateRegionIds`: length `N*N`, values in `0..N-1`, and every ID in that range present.

Manual draft is intentionally different: it can contain `-1` before completion and is not export data.

## 8. X Answer / Clue X Mapping

For both completed sources, the common `GeneratedLevelDataSnapshot` fields are:

- `SolutionCats`: `List<CellPositionSnapshot>` -> V1 `solutionCats`.
- `InitialCats`: `List<CellPositionSnapshot>` -> V1 `initialCats`.

`CellPositionSnapshot` has integer `Row` and `Col` properties (`CoreSnapshots.cs`). `LevelDocument.ToCoreData` maps them to `CellPosition(Row, Col)`, confirming the existing zero-based coordinate convention. The mapper for a completed Manual level builds its checked data from draft cell indexes using `Row = cell / N`, `Col = cell % N`; it maps X Answers to solution cats and Clue X to initial cats (`ManualLevelChecker.Check`).

For Auto, both arrays come from `Result.Data`; for completed Manual, both come from `ManualEvidence.Data`. `GeneratedLevelValidator` checks in-bounds solution coordinates, exactly N solutions, row/column/region uniqueness, non-touching answers, and that initial cats are unique/in bounds/subsets of solution cats. Lists are projected and stored as lists; no inspected document mapper sorts them, so a future deterministic writer should preserve their stored order as V1 requests.

## 9. Identity / Difficulty Mapping

`levelId` is `LevelDocument.LevelId` (`string`). Auto creates it from `LevelDocument.Id(input.LevelIndex)`, which delegates to `LevelExportIdentityFactory.BuildLevelId` (`level_` plus formatted positive index). Manual commit assigns the same value after allocating/reusing its `LevelIndex` (`DocumentRepository.CommitManual`). `LevelDocument.Validate` requires it to equal `Id(LevelIndex)`, be non-empty, and survive decode/reopen. Rename methods change only `DisplayName`, revision, and timestamp; they do not change `LevelId`.

`displayName` is `LevelDocument.DisplayName` (`string`). Auto initializes it with `DefaultName`; Manual starts from the normalized author value and commit normalizes it. The document validator requires a non-empty, non-whitespace name, which is stricter than V1's nullable/empty allowance. Rename changes this field without changing `levelId`.

`difficulty` is `GeneratedLevelDataSnapshot.ActualDifficulty` (global `DifficultyRank`, enum values `R1=1` through `R5=5` in `LevelPrimitives.cs`). Auto uses `Result.Data.ActualDifficulty`; Manual uses `ManualEvidence.Data.ActualDifficulty`, calculated by the manual check/human solve before completion. Both completed document validators currently constrain it to R1--R4. V1 conversion is a direct integer cast; V1 accepts the broader 1--5 range.

## 10. Export Eligibility

| Document state | Export V1? | Reason |
|---|---|---|
| Auto completed | YES, subject to future serializer | Validated Auto document has completed gameplay data and persisted `AutoRegionDisplayColors`. |
| ManualEvidence completed | YES, subject to future serializer | `!IsIncompleteManual`; `GetData()` plus `ManualEvidence.RegionDisplayColors` supplies all V1 content and document validation enforces V1-compatible region/color invariants. |
| ManualDraft complete but not finalized | NO | It remains `IsIncompleteManual`, has no completed `GeneratedLevelData`, no validated actual difficulty/evidence, and no common completed export representation. |
| ManualDraft containing `-1` | NO | It is incomplete authoring state and V1 rejects negative/non-contiguous Region IDs. |
| Invalid persisted document | NO | `DocumentCodec.Decode` calls `LevelDocument.Validate` and rejects it before consumers receive it. |

The smallest existing completed-state signal is `!document.IsIncompleteManual`, combined with successful `DocumentCodec.Decode`/`LevelDocument.Validate`. For an actual V1 writer, that is necessary but not sufficient today: Auto also needs a persisted color source.

## 11. Complete Mapping Table

| TXT V1 Field | Auto source | Manual completed source | Conversion | Status | Evidence |
|---|---|---|---|---|---|
| `formatVersion` | None | None | Emit literal integer `1` as envelope metadata | POLICY VALUE | V1 §4; not stored by `LevelDocument` |
| `levelId` | `LevelDocument.LevelId` (`string`) | `LevelDocument.LevelId` (`string`) | None | EXACT | `LevelDocument.Create`, `DocumentRepository.CommitManual`, `LevelDocument.Validate` |
| `displayName` | `LevelDocument.DisplayName` (`string`) | `LevelDocument.DisplayName` (`string`) | None | EXACT | `LevelDocument.Create`, `ManualLevelDocumentMapper.CreateCandidate`, `DocumentRepository.Rename` |
| `difficulty` | `Result.Data.ActualDifficulty` (`DifficultyRank`) | `ManualEvidence.Data.ActualDifficulty` (`DifficultyRank`) | Enum integer cast, R1--R4 -> `1..4` | SIMPLE CONVERSION | `GeneratedLevelDataSnapshot`; `DifficultyRank` |
| `boardSize` | `Result.Data.BoardSize` (`BoardDimensionsSnapshot`) | `ManualEvidence.Data.BoardSize` (`BoardDimensionsSnapshot`) | Emit `x`, `y` unchanged | EXACT | `LevelDocument.GetData`, `CoreSnapshots.cs` |
| `regionIds` | `Result.Data.RegionIds` (`List<int>`) | `ManualEvidence.Data.RegionIds` (`List<int>`) | Preserve row-major list unchanged | EXACT | `LevelDocument.GetData`, `ValidateRegionIds` |
| `regionDisplayColors` | `LevelDocument.AutoRegionDisplayColors` (`List<string>`) | `ManualEvidence.RegionDisplayColors` (`List<string>`) | Preserve canonical strings/index order | EXACT | `LevelDocument.Create`, `LevelDocument.ValidateAuto`, `ManualSnapshots.cs` |
| `solutionCats` | `Result.Data.SolutionCats` (`List<CellPositionSnapshot>`) | `ManualEvidence.Data.SolutionCats` (`List<CellPositionSnapshot>`) | Serialize exact `Row`, `Col` fields | EXACT | `GeneratedLevelDataSnapshot`, `CellPositionSnapshot` |
| `initialCats` | `Result.Data.InitialCats` (`List<CellPositionSnapshot>`) | `ManualEvidence.Data.InitialCats` (`List<CellPositionSnapshot>`) | Serialize exact `Row`, `Col` fields; emit `[]` if empty | EXACT | `GeneratedLevelDataSnapshot`, `GeneratedLevelValidator` |

## 12. Gaps / Conflicts

No mapping conflict found. Both completed sources own all V1 content; V1 `formatVersion` remains exporter policy metadata rather than a document migration requirement.

## 13. Recommended Exporter Boundary

The implemented writer takes one successfully validated, completed `LevelDocument`, rejects unfinished Manual drafts, and obtains common gameplay fields through `LevelDocument.GetData()`.

`LevelDocument.GetRegionDisplayColors()` now supplies the persisted completed color list for both sources. The correct future shape is: completed `LevelDocument` -> common completed export input (data plus persisted colors) -> one V1 mapper -> one UTF-8 JSON serializer. Do not split into Auto and Manual serializers.

## 14. Next Task

Implement the Unity-side V1 reader/integration. It must retain V1 validation, reject malformed input without remapping, and register imported levels separately from this EXE export path.
