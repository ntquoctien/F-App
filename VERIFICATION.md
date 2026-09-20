# Independent project verification

Verified 2026-09-11.

- Build.ps1 completed successfully in this project.
- 29 standalone tests passed; artifacts/test-results/standalone.trx.
- Core parity: 78 golden, 6 plans, 700 exact quality, 8 replays; zero mismatches.
- All 11 ProjectReference paths resolve inside this project.
- All 60 Core C# files match the extraction SHA256 manifest.
- Release ZIP verified: 496 files, every SHA256 matches dist/FarmdokuGenerator.
- Copied EXE smoke passed twice: artifacts/acceptance-20260911/run-1.txt and run-2.txt.
- Core/runtime/WinUI DLLs loaded from the copied app folder.
- Clean-machine acceptance remains pending; this host has development tools.

Open Farmdoku-App.sln to edit; double-click Build.cmd to test, publish and package.
No references, symlinks or synchronization to the game are needed to build/run.

## Stage UI.5 verification status — 2026-09-16

Completed evidence before verification was stopped:

- Release build succeeded with 0 warnings and 0 errors.
- 64/64 automated tests passed.
- WinUI smoke passed under `artifacts/ui5-final-verified-3/`.
- 15 separate Home, Auto Generator, Manual Designer, Level Library and Analytics captures were produced at 900×640, 1366×768 and 1400×800 DIP targets.

### Tests not completed

| Test/acceptance step | Status | Why it is incomplete |
|---|---|---|
| Atomic workspace switching | Not automated | The smoke does not drive the native `FolderPicker`, simulate a failed repository load, or assert that the old workspace remains active until the replacement loads successfully. This needs an injectable picker/test seam or a dedicated interactive acceptance run. |
| Auto/Library detail isolation | Not passed | Review found that Auto and Library still share the current detail state. Closing the pane during navigation does not prove that a previous Library document cannot reopen from Auto, and an in-flight Library preview is not covered by smoke. |
| Library sole-selection Edit/Rename semantics | Not passed | The smoke covers review/tag mutations, but not the sequence “select A and B, preview B, deselect B”. Review found that the action can still reference the previously previewed document instead of the sole remaining selection. |
| Analytics `View matching levels` drill-down | Not automated | The UI action exists for actual-difficulty rows, but smoke does not invoke it and assert the exact resulting Library filter and destination state. |
| Manual board keyboard operation and screen-reader naming | Not automated | Keyboard handling and automation names were implemented, but no UI Automation test sends arrow/Enter/Space input or verifies the announced cell name. |
| Manual 10×10 at 900×640 DIP | Not completed | The retained compact capture uses a 5×5 board. It does not prove the approved ~32 DIP minimum cell target or the internal-scroll behavior for a real 10×10 draft. |
| Automated visual comparison with the five `UI_Ex` references | Not automated | Captures were reviewed manually. No stable tolerance, masking rules, or approved golden images exist for pixel/image-diff assertions; the references are illustrative rather than pixel-identical specifications. |
| Canonical `artifacts/ui5-final` evidence set | Not release-clean | `artifacts/ui5-final/winui-smoke-failure.txt` records a rerun against a non-empty smoke workspace. The successful current evidence is in `artifacts/ui5-final-verified-3/`; canonical replacement/cleanup was stopped before completion. |
| Retained build and unit-test transcripts | Not completed | The console runs passed, but no final MSBuild log or TRX was written alongside the Stage UI.5 screenshots before the user requested that build/test work stop. |

Stage UI.5 visual implementation is retained, but the rows above must not be reported as passed. Work stopped by explicit user request; no additional build, test, cleanup, or source change was performed after documenting this status.

## Manual Designer UI rebuild D3 visual acceptance — 2026-09-19

- Seven canonical captures were produced under `artifacts/manual-ui/D3-evidence-2/`: `manual-main`, `manual-palette`, `manual-validation`, `manual-new`, `manual-resize-shrink`, `manual-save-success`, and `manual-unsaved`.
- Seven equal-display-region comparison sheets were produced under `artifacts/manual-ui/D3-evidence-2/comparisons/` against all six actual underscore-named `Manual_Design_UI` references.
- `artifacts/manual-ui/D3-evidence-2/visual-comparison.md` records every Visual Blocking Rule and classifies the remaining visible differences.
- No blocking structural mismatch remains: horizontal Mode/Tool groups, dominant Board workspace, non-overlapping right Inspector at Wide, mutually exclusive Inspector content, compact bottom Validation summary, and approved header order are present.
- Wide canonical evidence uses exact 1400×800 DIP. Inspector width is 300 DIP; Board grid remains 280 DIP with Inspector closed or open.
- The product owner's instruction to continue D3 permits proceeding despite the previously documented display cap. Exact 1920×1080 DIP remains unverified: the current host caps that request at 1539.2×844 DIP at raster scale 1.25.
- Manual Designer completion remains subject to STOP CHECKPOINT D product-owner visual sign-off.

## Manual Designer Incomplete Draft Persistence — 2026-09-19

- End-to-end regression `IncompleteDraftReopensPromotesAndDoesNotEnterDuplicateGroups` passed.
- Full Release suite passed: 78 tests, 0 failed.
- Release Desktop build passed with 0 warnings and 0 errors.
- Isolated WinUI smoke passed: `artifacts/manual-incomplete-draft/task-5/smoke/winui-smoke.txt`.
- Vietnamese user guidance now explains saving, reopening, restrictions, and promotion of an Incomplete draft in `MANUAL_DESIGNER_HUONG_DAN_SU_DUNG.txt`.
- The known host cap for exact 1920×1080 DIP remains documented in the smoke responsive manifest; it is not a Task 5 failure.
