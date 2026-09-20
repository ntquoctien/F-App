# Phase 4 progress

Checkpoint date: **2026-09-15**

## Status

**STAGE 4.2 COMPLETE — Phase 4 is not complete.**

Stages 4.0, 4.1 and 4.2 are complete. Stage 4.3 validation/integration/release acceptance remains. Stage 4.1 evidence below is historical; current evidence is listed under Stage 4.2.

Read `PHASE4_RESEARCH_AND_DESIGN.md` for the source audit and architecture decisions.

## Stage 4.1 delivered

### LevelDocument schema v3

- Real `ManualLevelEvidenceSnapshot` in the shared `LevelDocument`; no fabricated Auto Generator result.
- Manual payload includes board data, exact/unique witness, Human Solver evidence, evaluation, duplicate signature, region display colors, check time and optional Auto-copy origin ID.
- v1/v2 documents migrate in memory; legacy schema-v2 documents marked Manual are converted to real Manual evidence.
- Auto documents keep their established plan/input/result/R4/family contract.
- Source-aware common accessors feed Repository, Library Index, Analytics and preview.
- Manual boards accept 5×5–10×10; Auto Generator limits remain unchanged.

### Editor/application foundation

- One `ManualLevelDraft` state for Region IDs, X Answers, Clue X, display colors, name, identity, dirty state and version.
- Required invariant: exactly N Regions, exactly N X Answers and `Clue X ⊆ X Answers`.
- Commands for Paint Cell/Stroke, Fill, Erase, Toggle X, Toggle Clue, Clear Layer, Replace Region, Rectangle Paint and display color.
- A drag/stroke passed as one cell sequence is one Undo action.
- Undo/Redo history, redo invalidation and a 200-command bound.
- Removing an X Answer removes its corresponding Clue X in the same command.
- Live counters and lightweight validation.
- Full Check uses existing Core Structural Validator, Region Connectivity, Exact Solver, unique witness comparison, Human Solver through R4, difficulty, quality and duplicate signature.
- Full Check has immutable snapshot/version semantics and an async worker entry point.

### Repository and Library

- Atomic `CommitManual` allocates the next available technical ID under the existing repository lock.
- Manual edit keeps identity, CreatedUtc, ReviewStatus and Tags and increments revision once.
- Auto-as-Manual-copy has a new identity and records `OriginLevelId`; it never modifies the Auto source.
- Display names normalize with trim and are unique case-insensitively across the strict repository.
- Name and exact-content duplicate checks are repeated under the write lock.
- Manual entries are indexed/queryable/analyzable with `BlueprintFamily = Manual`.
- Existing R4-only signature semantics for Auto R1–R3 were retained; Manual topology/X signatures use common board data.
- Library size filter now includes size 5.

### WinUI foundation harness (replaced in Stage 4.2)

The `Manual foundation` tab can create a 5×5–10×10 draft and exercise Paint, Fill, Erase, X Answer, Clue X, Clear Layer, Undo/Redo, counters, row-major state preview, live issues, asynchronous Full Check and Manual save/reopen through the shared Library. It intentionally uses a technical cell-index harness; the direct board canvas and visual tools are Stage 4.2.

## Stage 4.1 verification (historical)

- Full tests: **54 passed, 0 failed, 0 skipped**.
  - 43 existing Phase 2/3 tests.
  - 11 focused Stage 4.1 tests.
- Core parity: **78 cases, 0 mismatches**.
- Planning/replay/quality: **6 plans, 8 ordered replays, 700 exact quality samples passed**.
- Release solution build: **0 warnings, 0 errors**.
- Existing WinUI smoke: **PASS** — load, generation, save/reopen, index, preview, analytics, rename, review/tags, search, 1,000-row plan, override, dirty state and real Pause/Resume/Cancel.
- Protected integrity: **142 files checked, 0 mismatches** against the Phase 3 SHA-256 manifest for Core/golden fixtures.

Evidence:

- `artifacts/phase4-stage41/phase4-stage41-complete.trx`
- `artifacts/phase4-stage41/winui-smoke-final/winui-smoke.txt`
- `artifacts/phase4-stage41/protected-integrity.txt`

Commands:

```powershell
dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --no-restore --logger "trx;LogFileName=phase4-stage41-complete.trx" --results-directory artifacts/phase4-stage41
dotnet run --project src/Parity/MeowDoku.Parity.csproj -c Release --no-restore -- tests/Fixtures/PortableParity
dotnet build Farmdoku-App.sln -c Release --no-restore
dotnet run --project src/App/Desktop/FarmDoku.Generator.Desktop.csproj -c Release --no-build -- --smoke artifacts/phase4-stage41/winui-smoke-final --exit
```

## Files changed in Stage 4.1

- `src/App/Documents/ManualSnapshots.cs` (new)
- `src/App/Documents/LevelDocument.cs`
- `src/App/Documents/DocumentCodec.cs`
- `src/App/Application/ManualDesigner.cs` (new)
- `src/App/Application/DocumentRepository.cs`
- `src/App/Application/LibraryIndex.cs`
- `src/App/Application/ProductionBatchSession.cs`
- `src/App/Desktop/MainWindow.xaml`
- `src/App/Desktop/MainWindow.xaml.cs`
- `src/App/Desktop/RowViewModel.cs`
- `src/App/Tests/Phase4FoundationTests.cs` (new)
- `src/App/Tests/Phase3FoundationTests.cs`
- `UI_SPEC.md`
- `PHASE4_PROGRESS.md`

No files under `src/Core`, Unity, `_SDK` or parity golden fixtures were changed. This directory is not a Git repository, so there is no branch/commit/diff workflow.

## Stage 4.2 delivered

- Replaced the technical cell-index harness with a full-width Manual Designer tab: name, counters, dirty badge, tool rail, board, Region Palette, Level Check and action bar.
- New Manual Level dialog: size 5–10, empty-board preview, normalized/unique display-name validation. Duplicate names are rejected, never silently overwritten.
- Brush/Eraser click and drag, interpolation across skipped pointer samples, pointer capture/cancellation, one Undo per stroke; Fill, Picker, Rectangle and Replace Region by ID.
- Region/X Answer/Clue X modes share one draft. Clue X requires an existing X Answer. Clear operations ask for confirmation.
- Undo/Redo, 200-command bound; mode/tool shortcuts synchronize the visible selected state.
- Presets protected from deletion; custom colors normalize/deduplicate, persist across app restarts and can be removed. Region identity is independent of display color.
- Custom Color dialog: visual HSL spectrum, Hue, alpha, HEX, RGB/RGBA and HSL inputs, previous/current colors. Apply changes the Region; Add to Palette stores a reusable color.
- Hover row/column/Region/X/Clue and targeted issues; display toggles; 50–200% zoom, viewport-based Fit, scroll/pan. Display state does not dirty the level.
- Full Check runs off the UI thread, retains results until a draft edit and reports actual difficulty. Save captures the UI workspace before worker execution, locks editing during check/save, and awaits Library refresh before returning.
- Library opens Manual for edit and Auto as a new Manual copy. New/open/close guard unsaved changes with Save/Discard/Cancel.
- Light editor layout follows the supplied reference's tool/board/palette arrangement. Existing app tab navigation is retained; this is not a pixel-for-pixel sidebar redesign. Content scrolls at smaller window sizes.

### Stage 4.2 verification

- **63 tests passed**, 0 failed, 0 skipped (`artifacts/phase4-stage42/stage42.trx`). Includes a regression that first reproduced skipped cells during fast drag.
- **78 Core parity cases, 0 mismatches**; 6 plans, 8 ordered replays and 700 exact quality samples passed.
- Release solution build: **0 warnings, 0 errors**. Final desktop rebuild also checked after visual adjustments.
- Real WinUI smoke: **PASS**, including all previous Auto/Library checks and Manual draft tools, counters/validation, persisted palette, actual Custom Color dialog/HSL/RGBA, Manual save/reopen/check and retained validation errors.
- **142 protected Core/golden files checked, 0 mismatches** (`artifacts/phase4-stage42/protected-integrity.txt`).
- Final smoke artifacts: `artifacts/phase4-stage42/smoke-20260915-complete/` (`winui-smoke.txt`, `manual-ui-smoke.txt`, `manual-designer.png`, `custom-color.png`). Rendered images inspected for layout/readability.
- Desktop smoke drives editor commands and real WinUI controls programmatically. It does not substitute for the designer's physical mouse/keyboard acceptance session.

### Stage 4.2 files

Application: `ManualDesigner.cs`, `ManualEditorInteraction.cs`, `RegionPalette.cs`.
Desktop: `Controls/ManualBoardEditor.cs`, `Controls/ManualDesignerPanel.xaml(.cs)`, `Controls/CustomColorEditor.xaml(.cs)`, `MainWindow.xaml(.cs)`, `LocalPreferences.cs`.
Tests: `Phase4FoundationTests.cs`, `Phase4UiFoundationTests.cs`. Documentation: this file and `UI_SPEC.md`.

## Remaining Stage 4.3 scope

Full validation/integration acceptance, broader edit/copy/unsaved workflow tests, final packaging and release verification remain Stage 4.3. No new release ZIP was published in Stage 4.2. Advanced arbitrary selection remains deferred by Stage 4.0. Human Solver difficulty still evaluates the Region board, without consuming Clue X.

## Exact next action

Start Stage 4.3 using the approved Phase 4 Task Prompt. Review the validation/integration acceptance matrix and release criteria before publishing. Do not mark Phase 4 complete based only on Stage 4.2.


