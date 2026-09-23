# Farmdoku `level.txt` Format V1

## 1. Status and scope

This is the proposed V1 exchange contract: one UTF-8 `.txt` file contains one JSON level. It is documentation only. No TXT writer, reader, Unity loader, `LevelConfigSO`, runtime, gameplay, Unity asset, or Farmdoku-App source is changed.

The contract preserves level content; it does not copy Unity YAML, GUIDs, `fileID`, `m_Script`, or `.meta` data. It does not require `TXT -> .asset`.

## 2. Evidence, V1 decisions, policy, and future work

### A. Verified Unity facts

- Unity's existing `MeowdokuLevelDefinition` serializes `levelId`, `displayName`, `difficulty`, `boardSize`, `regionIds`, `solutionCats`, and `initialCats`.
- `boardSize.x` is width and `boardSize.y` is height. Coordinates are zero-based `(Row, Col)`. `regionIds` is row-major: `index = row * width + column`.
- Unity's current `LevelValidator` accepts nonnegative, non-contiguous Region IDs when their distinct count is N on an N×N board. `Level_001.asset` demonstrates `{0,2,4,7}`.
- Unity's enum is `R1=1`, `R2=2`, `R3=3`, `R4=4`, `R5=5`.
- `solutionCats` is the complete X Answer set; `initialCats` is the Clue X subset, displayed as locked Cats at runtime.

Source evidence: [UNITY_LEVEL_ASSET_DATA_SPEC.md](UNITY_LEVEL_ASSET_DATA_SPEC.md), especially sections 3–7.

### B. V1 exchange-format decisions

V1 adds `regionDisplayColors` and is deliberately stricter than historical Unity assets: it requires contiguous Region IDs `0..N-1` because colors are indexed by Region ID. This does not change, reinterpret, or invalidate legacy `.asset` data.

### C. Current EXE production writer policy

Farmdoku EXE level records keep actual authored colors in `ManualDraft.RegionDisplayColors` and `ManualEvidence.RegionDisplayColors`, as canonical uppercase RGBA HEX strings. For an N×N board, `RegionDisplayColors.Count == N` and `RegionDisplayColors[regionId]` is that region's display color. Normal Auto generation and Manual authoring use Region IDs `0..N-1`. The current production writer emits difficulties `1..4` only. These are writer policies, not limits of the V1 format parser.

### D. Future Unity loader behavior

The future loader must decide how to handle legacy `.asset` data and configuration registration. V1 validation must not silently remap legacy IDs, generate missing colors, or fall back to Unity's fixed palette for malformed V1 TXT.

## 3. File envelope

One file contains one JSON object encoded as UTF-8.

```text
formatVersion, levelId, displayName, difficulty, boardSize,
regionIds, regionDisplayColors, solutionCats, initialCats
```

All listed properties are required. The file name is not identity: a reader must use `levelId` from JSON and must not infer or replace it from the `.txt` name or folder position.

Unknown top-level properties may be ignored by a V1 reader for forward compatibility. A V1 writer emits only the properties defined in this document unless a later approved extension says otherwise.

## 4. Required fields

| JSON field | JSON type | Required value | V1 rule |
|---|---|---|---|
| `formatVersion` | integer | `1` | Reject any other version. |
| `levelId` | string | Non-null, non-empty | Preserve as the logical ID; it is not a file name or config index. |
| `displayName` | string | Non-null; may be empty | Preserve authoring metadata. |
| `difficulty` | integer | `1..5` | Format accepts all current Unity enum values. See section 7 for writer policy. |
| `boardSize` | object | Non-null `{ "x": positive integer, "y": positive integer }`, with `x == y` | `x` is width/columns; `y` is height/rows. |
| `regionIds` | integer array | Non-null; length `N*N`; `Set(regionIds) == {0,1,...,N-1}` | Row-major sequence. Index and integer value are semantic. |
| `regionDisplayColors` | string array | Non-null; length `N` | Entry `i` is the display color for Region ID `i`. |
| `solutionCats` | coordinate array | Non-null; exactly `N` valid X Answer coordinates | Complete answer set. |
| `initialCats` | coordinate array | Non-null; valid Clue X subset; may be `[]` | Emit `[]`, never omit or use `null`, when no clues exist. |

`N` is `boardSize.x`, equal to `boardSize.y`.

## 5. Nested values

### Board size

```json
{ "x": 4, "y": 4 }
```

`x` and `y` must be JSON integers. They may not be absent, null, strings, fractions, zero, or negative. V1 is not fixed to 4×4.

### Coordinates

Each `solutionCats` or `initialCats` entry is an object with exact, case-sensitive names:

```json
{ "Row": 0, "Col": 2 }
```

`Row` and `Col` are zero-based JSON integers. `0 <= Row < y` and `0 <= Col < x`. Do not use `row`, `col`, `x`, `y`, strings, fractions, or one-based coordinates.

Coordinate membership is gameplay-semantic. `solutionCats` must satisfy existing Unity validation: in bounds, unique, one per row/column/region, non-touching including diagonals. `initialCats` must be in bounds, unique, and belong to `solutionCats`.

### Region display colors

```json
"regionDisplayColors": [
  "#E57373FF",
  "#64B5F6FF",
  "#81C784FF",
  "#FFD54FFF"
]
```

`regionDisplayColors[i]` is the actual authored display color for Region ID `i`. Every item must be canonical uppercase `#RRGGBBAA`:

- exactly 9 characters including `#`;
- exactly 8 uppercase hexadecimal digits after `#`;
- `RRGGBB` is RGB and `AA` is alpha.

Valid: `#E57373FF`.

Invalid: `#E57373`, `#e57373ff`, `E57373FF`, `red`, `rgba(...)`, shorthand hexadecimal, color names, and RGB/HSL objects.

`CustomRegionColors` from `settings.json` is a reusable editor palette, not authored level data; it is outside V1 TXT.

## 6. Region IDs and array order

For width `N`:

```text
regionIds[index] is the Region ID at (row, column)
index = row * N + column
```

V1 requires both:

```text
regionDisplayColors.Length == N
Set(regionIds) == {0, 1, ..., N - 1}
```

Thus every used Region ID has exactly one color and array order is semantic: `regionDisplayColors[regionId]` is the color lookup. V1 rejects a duplicate/missing ID condition or any `regionId < 0` or `regionId >= N`.

This is a V1 exchange invariant only. Existing Unity runtime validation historically permits non-contiguous IDs such as `Level_001.asset`'s `{0,2,4,7}`; that historical fact remains unchanged. Legacy asset compatibility is future loader design.

Writers and readers must preserve the exact `regionIds` sequence. For `solutionCats` and `initialCats`, coordinate membership—not list order—defines gameplay. A writer should preserve source order for deterministic round-trip and fingerprint compatibility; a reader must not redefine the gameplay solution from list order unless an existing consumer explicitly depends on it.

## 7. Difficulty: format validity versus production policy

**V1 format contract:** `difficulty` is an integer in `1..5`, corresponding to the existing Unity enum `R1..R5`. A V1 reader accepts those values.

**Current EXE production writer policy:** emits only `1..4`. It does not emit R5 today.

R5 later becoming an approved production difficulty does not require a new TXT format version. A future V1 writer policy change is separate from reader compatibility and must not alter enum values.

## 8. Error behavior

V1 parsing is all-or-nothing. A reader rejects the entire file with a field-specific error and does not silently default, coerce, partially load, renumber Region IDs, generate colors, or use `RegionColorPalette` as fallback.

| Input condition | Required V1 reader behavior |
|---|---|
| Invalid UTF-8, invalid JSON, or root not an object | Reject file. |
| Missing required field or required field is `null` | Reject file. |
| Wrong JSON type, including quoted numbers | Reject file. |
| Missing, non-integer, or unsupported `formatVersion` | Reject before using level content. |
| `difficulty` outside `1..5` | Reject as unsupported V1 difficulty. |
| Invalid `boardSize`, coordinate, solution/clue relationship, duplicate coordinate, row/column/region conflict, or adjacent answers | Reject as invalid content. |
| `regionDisplayColors` missing or null | Reject file. |
| `regionDisplayColors.Length != N` | Reject file. |
| A malformed or non-canonical color string | Reject file. |
| A missing/duplicate Region ID, an ID outside `0..N-1`, or set not exactly `{0..N-1}` | Reject file. |
| Unknown extra top-level property | May ignore. |

Format validation does not replace existing `LevelValidator` or generator-quality validation. The future reader should run the existing validator after mapping to a Unity definition, but that reader is not implemented here.

## 9. Examples

### Legacy Unity representation: `Level_001.asset`

`Level_001.asset` has `regionIds`:

```json
[2, 2, 4, 2, 7, 2, 2, 0, 2, 2, 0, 0, 2, 2, 2, 2]
```

Its ID set is `{0,2,4,7}` and it has no per-level `regionDisplayColors`. This is verified historical Unity asset data, not a V1-compliant TXT example. No colors are fabricated for it.

### Illustrative V1-compliant 4×4 JSON

The following is an illustrative V1 value set only. It is not extracted from, converted from, or a rewrite of `Level_001.asset`; its colors are illustrative and not Unity evidence.

```json
{
  "formatVersion": 1,
  "levelId": "illustrative_v1_4x4",
  "displayName": "Illustrative V1 4x4",
  "difficulty": 2,
  "boardSize": { "x": 4, "y": 4 },
  "regionIds": [0, 0, 1, 0, 2, 0, 0, 3, 0, 0, 3, 3, 0, 0, 0, 0],
  "regionDisplayColors": [
    "#E57373FF",
    "#64B5F6FF",
    "#81C784FF",
    "#FFD54FFF"
  ],
  "solutionCats": [
    { "Row": 0, "Col": 2 },
    { "Row": 1, "Col": 0 },
    { "Row": 2, "Col": 3 },
    { "Row": 3, "Col": 1 }
  ],
  "initialCats": [
    { "Row": 0, "Col": 2 }
  ]
}
```

The example demonstrates V1 representation only. No writer emitted it, no reader loaded it, and it has not been certified by runtime, generator, or end-to-end testing.

## 10. Outside V1 content

The following remain outside V1 `level.txt`:

- `CustomRegionColors` / reusable editor palette from `settings.json`;
- Unity YAML, GUID, `fileID`, `m_Script`, `.meta`, and asset references;
- `LevelConfigSO.second`, `LevelConfigSO.type`, and config progression order;
- editor zoom, tool/selection state, and undo history.

## 11. Checks required when implementation begins

1. A writer emits the nine required fields as UTF-8 JSON and preserves every row-major region index/value.
2. A reader accepts valid V1 colors and rejects every malformed color form listed above.
3. A reader rejects missing/null colors, wrong color count, and non-contiguous/out-of-range Region IDs without remapping or palette fallback.
4. Round-trip preserves coordinate membership and source list order without assigning gameplay semantics to coordinate ordering.
5. Reader accepts `difficulty` 1–5; current writer tests prove it emits only 1–4.
6. An empty clue list round-trips as `initialCats: []`.
7. Existing `LevelValidator` runs after mapping, and a focused integration test loads a real emitted TXT through the future loader before claiming end-to-end compatibility.

## 12. Self-review against asset spec

No contradiction is introduced with `UNITY_LEVEL_ASSET_DATA_SPEC.md`: that document records the historical Unity contract, including non-contiguous IDs and fixed-palette rendering. This document explicitly labels contiguous IDs and per-level colors as additional V1 exchange requirements, not as historical Unity runtime requirements.
