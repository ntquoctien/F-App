# TXT V1 E2E Fixtures

Both files in this folder are emitted by `LevelTxtV1Exporter.Write` in
`LevelTxtV1E2EFixtureTests`. They are UTF-8 JSON without a BOM.

## auto_e2e_v1.txt

- Source: completed Auto `LevelDocument`, committed and reopened before export
- `formatVersion`: `1`
- `levelId`: `level_001`
- `displayName`: `Level 1`
- `difficulty`: `1`
- `boardSize`: `{ "x": 6, "y": 6 }`
- `regionIds`: `[0, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 1, 1, 1, 3, 3, 3, 2, 1, 2, 3, 4, 3, 2, 2, 2, 3, 4, 4, 2, 2, 3, 3, 3, 5]`
- `regionDisplayColors`: `["#E57373FF", "#64B5F6FF", "#81C784FF", "#FFD54FFF", "#BA68C8FF", "#4DB6ACFF"]`
- `solutionCats`: `[{ "Row": 0, "Col": 0 }, { "Row": 1, "Col": 3 }, { "Row": 2, "Col": 1 }, { "Row": 3, "Col": 4 }, { "Row": 4, "Col": 2 }, { "Row": 5, "Col": 5 }]`
- `initialCats`: `[]`

## manual_e2e_v1.txt

- Source: finalized `ManualEvidence` (not a `ManualDraft`)
- `formatVersion`: `1`
- `levelId`: `level_001`
- `displayName`: `TXT V1 E2E Manual`
- `difficulty`: `2`
- `boardSize`: `{ "x": 5, "y": 5 }`
- `regionIds`: `[0, 0, 0, 1, 1, 0, 3, 3, 1, 1, 0, 2, 3, 3, 3, 4, 2, 3, 3, 3, 4, 4, 3, 3, 3]`
- `regionDisplayColors`: `["#102030FF", "#405060FF", "#708090FF", "#A0B0C0FF", "#D0E0F0FF"]`
- `solutionCats`: `[{ "Row": 0, "Col": 2 }, { "Row": 1, "Col": 4 }, { "Row": 2, "Col": 1 }, { "Row": 3, "Col": 3 }, { "Row": 4, "Col": 0 }]`
- `initialCats`: `[{ "Row": 0, "Col": 2 }]`
