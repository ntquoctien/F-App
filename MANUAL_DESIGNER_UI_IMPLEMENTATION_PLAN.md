# Manual Designer UI Implementation Plan

Goal:
Rebuild Manual Designer according to
MANUAL_DESIGNER_UI_UX_SPEC.md and Manual_Design_UI references while
preserving existing editor behavior.

> **For agentic workers:** Execute exactly one numbered implementation task per Codex conversation/session. Use TDD for behavior changes, run only that task's focused checks, save evidence, update progress, then stop and wait for product-owner instruction. Never continue automatically to the next task.

**Architecture:** Keep `ManualLevelDraft`, `ManualEditorInteraction`, existing validation/checking, repository mapping, and editor commands as the behavioral core. Recompose the existing WinUI `ManualDesignerPanel` into a board-first shell with a compact header/toolbar, a contextual three-tab Inspector, and a fixed bottom command bar; make only the smallest code-behind and board-control changes required for state projection, responsive reflow, accessibility, and visual evidence.

**Tech stack:** .NET 8, WinUI 3, Windows App SDK 1.7.260224002, XAML plus code-behind, xUnit 2.9.2. No new packages.

**Spec:** `D:\ASTeam\Farmdoku-App\MANUAL_DESIGNER_UI_UX_SPEC.md`

## Global constraints

- Plan only in this document; implementation starts only after product-owner approval.
- Manual board size remains `5 <= N <= 10`, sourced only from `ManualLevelDraft.MinimumSize` and `ManualLevelDraft.MaximumSize`.
- Preserve Portable Core, gameplay rules, `LevelDocument` semantics, repository behavior, generator algorithms, exact solver, and human solver.
- Preserve `ManualLevelDraft` as editor state; do not duplicate draft state in a ViewModel or responsive-layout model.
- Use existing WinUI resources, `SymbolIcon`, Segoe Fluent `FontIcon`, and the approved Icon Semantic Mapping; add no UI, icon, chart, or theme package.
- Use system theme resources. The dark reference images define hierarchy and proportions, not a forced dark theme.
- No editor panel may overlay the Board during normal editing. Dialogs and deliberate modal confirmation are the only overlays.
- Primary responsive layout uses Grid star/Auto sizing, MinWidth/MaxWidth, and XAML `VisualStateManager`; code-behind may select only state that cannot be expressed declaratively.
- Minimum supported client area is 900×640 DIP. Acceptance sizes are 900×640, 1100×700, 1366×768, 1400×800, and 1920×1080 DIP.
- At 900×640, a 10×10 board must remain usable; prefer hiding labels/secondary chrome or internal Board scrolling over shrinking cells below the target 32 DIP when space permits.
- Every task ends in a buildable/testable state and a visual or behavioral checkpoint. The current folder has no `.git`; use the proposed commit message when execution occurs in a Git worktree, otherwise retain the named evidence folder as the checkpoint.

### Execution budget rule

- At the start of every implementation session, read both `MANUAL_DESIGNER_UI_IMPLEMENTATION_PLAN.md` and `MANUAL_DESIGNER_UI_PROGRESS.md`; the progress file is the persistent source of execution status.
- One Codex conversation/session may execute exactly one implementation task: A1 only, A2 only, through D3 only.
- Do not combine adjacent tasks and do not proceed from a completed task to the next task automatically.
- After the selected task: run only its focused tests/build named in that task, update every applicable section of `MANUAL_DESIGNER_UI_PROGRESS.md`, save the named evidence, stop, and wait for explicit product-owner instruction.
- Never infer completion from chat history. A task is complete only when its progress checkbox, Last Verified, focused check results, evidence path, and changed-file list are recorded in the progress file.
- Product-owner visual approval is mandatory at Stop Checkpoints A, B, C, and D. Passing automated checks does not waive checkpoint approval.

---

## 1. Files and components discovered

### Primary Manual Designer UI

- `src/App/Desktop/Controls/ManualDesignerPanel.xaml` — current header, inline resize surface, Compact section switcher, vertical Cell Mode/Tool pane, Board host, combined Palette/Display pane, horizontal Validation Expander, and bottom commands.
- `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs` — draft binding/rendering, palette creation, tool/mode handlers, New/Resize/unsaved dialogs, responsive `SizeChanged` logic, validation UI, full check/save flow, shortcuts, smoke capture.
- `src/App/Desktop/Controls/ManualBoardEditor.cs` — square canvas rendering, row/column labels, region/X/Clue rendering, hover/pending overlays, pointer editing, keyboard cell navigation, and automation name.
- `src/App/Desktop/Controls/CustomColorEditor.xaml` and `.xaml.cs` — existing HSL/RGBA/HEX editor and visual spectrum; retain and host from the Palette Inspector.
- `src/App/Desktop/App.xaml` — existing shared `PanelSurfaceStyle`, `FeatureButtonStyle`, and `CaptionTextStyle`; only Manual-specific reusable styles justified by repeated controls should be added here.

### Existing behavioral components to preserve

- `src/App/Application/ManualDesigner.cs`
  - `ManualLevelDraft` and size constants 5–10.
  - `PreviewResize`, `Resize`, atomic history, `Undo`, `Redo`, dirty checkpoint.
  - `ManualLevelValidator`, `ManualLevelChecker`, `ManualCheckResult`, `ManualLevelDocumentMapper`.
- `src/App/Application/ManualEditorInteraction.cs`
  - `ManualRegionTool`, `ManualDisplayOptions`, pointer/drag interpolation, Brush/Fill/Picker/Eraser/Rectangle/Replace behavior.
- `src/App/Application/RegionPalette.cs`
  - preset colors, custom-color normalize/deduplicate/remove behavior, RGBA/HSL conversion.
- `src/App/Desktop/MainWindow.xaml` and `.xaml.cs`
  - hosts `ManualDesignerPanel`, supplies workspace/XamlRoot, reload callback, navigation dirty state, Library→Manual load, workspace/close unsaved guards, window resizing and smoke screenshots.

### Existing tests and verification hooks

- `src/App/Tests/Phase4FoundationTests.cs` — resize preservation/impact/Undo/Redo, validation, level mapping/save/name/content rules.
- `src/App/Tests/Phase4UiFoundationTests.cs` — tool interaction, display state, color conversion/palette, fast drag.
- `ManualDesignerPanel.RunSmokeAsync` — real WinUI control/dialog/save/reopen smoke.
- `MainWindow.RunSmokeIfRequested` — client-size control and screen capture.

### Reference-image filename mapping

All six files are 1672×941 pixels. The files actually present use underscores and this content order:

| Prompt meaning | Actual file |
|---|---|
| Main editor | `Manual_Design_UI/00_manual-designer-main.png` |
| New level | `Manual_Design_UI/01_manual-designer-new-level-dialog.png` |
| Resize shrink | `Manual_Design_UI/02_manual-designer-resize-board-shrink-dialog.png` |
| Save success | `Manual_Design_UI/03_manual-designer-save-success.png` |
| Unsaved changes | `Manual_Design_UI/04_manual-designer-unsaved-changes-dialog.png` |
| Validation Inspector | `Manual_Design_UI/05_manual-designer-validation-panel.png` |

The prompt's expected 02–05 numbering is different. Implementation and comparison scripts must use the actual filenames above.

---

## 2. Current Manual Designer Structure

### Current header

`ManualDesignerPanel.xaml` `EditorRoot` row 0 contains a 280-DIP `LevelName` TextBox, centered `BoardCounter`/`RegionCounter`/`XCounter`/`ClueCounter`, a hardcoded-color `DirtyBadge`, and `New`. `ManualDesignerPanel.xaml.cs` `Render`, `NameCommitted`, `BindDraft`, and `DirtyChanged` populate it. Board Size is not directly editable in this header.

### Current Cell Mode

`ToolsPane` contains a local `CellModeStyle` and a three-column RadioButton Grid for Region, X Answer, and Clue X. `LayerChanged` maps the `Tag` to `ManualLayer` and changes `ToolHint`. It is embedded in the large left pane instead of the main toolbar.

### Current Tool area

The same 200-DIP/180-DIP left `ToolsPane` contains six vertically stacked RadioButtons and three Clear buttons plus an always-open InfoBar. `ToolChanged`, `ConfirmClear`, and keyboard shortcuts in `PanelKeyDown` are the existing behavior. This pane permanently competes with Board width at Wide and Medium sizes.

### Current Board container

`BoardHost` is the center bordered surface. `BoardScroller` hosts `ManualBoardEditor`, initially 600×600. `ResizeBoard` computes a square from the current viewport with fixed fallbacks/caps and `UpdateResponsiveLayout` invokes it. `ManualBoardEditor` draws the board into a bitmap, separately manages pending and hover rectangles, always allocates row/column labels, and supports pointer plus keyboard actions.

### Current Region Palette

`PalettePane` is a 230-DIP right pane containing Regions, default colors, custom colors, selected Region, then all Display toggles and hover details in one ScrollViewer. `RenderPalette`, `Swatch`, `SelectRegion`, `ApplyCustomColor`, `RemoveCustomColor`, `OpenCustomColor`, `RegionPalette`, and `CustomColorEditor` implement working behavior. Palette, Display, and hover information are not contextual tabs.

### Current Validation

`ValidationPanel` is a horizontal Expander in `EditorRoot` row 4 beneath the Board region. `RenderValidation` supplies flat strings and `ValidationSelected` focuses the first related cell/Region. It is hidden at Compact but expanded by default elsewhere, consuming vertical Board space. Full-check state is communicated through the page `EditorMessage`, not a dedicated Inspector view.

### Current bottom command bar

`EditorRoot` row 5 is a Grid containing Undo, Redo, Resize, Fit, Zoom In, Zoom Out, zoom text, Check Level, and Save. It has no persistent surface/divider and no clickable validation summary; Resize is here rather than next to Board Size in the header.

### Current responsive behavior

`ManualDesignerPanel.xaml.cs` handles `SizeChanged` and directly changes column widths/Visibility. At ≥1400 it shows Tools + Board + Palette. At 1100–1399 it normally shows Tools + Board and hides Palette. At <1100 it shows only one of Board/Tools/Palette using `CompactEditBar`; Palette and Display remain combined. Validation is hidden only at Compact. There are no XAML VisualStates, no contextual Inspector open/close model, and the primary board size can be constrained by secondary panes or fallback constants.

---

## 3. Current → Target Mapping

| Current UI | Problem | Target UI | Reference |
|---|---|---|---|
| Header has Level Name, counters, badge, New; no direct Board Size | Board Size feels creation-only and header hierarchy differs | Compact header with Level Name, numeric Board Size N, N×N display, Resize, counts, Saved/Unsaved, New | `00_manual-designer-main.png` |
| Large left `ToolsPane` | Permanently removes 180–200 DIP from Board and wastes height | Horizontal Mode + Tool toolbar above Board/Inspector | `00_manual-designer-main.png` |
| Cell Mode embedded inside left pane | Mode is visually secondary and separated from Board workflow | Compact segmented Region/X Answer/Clue X group at toolbar start | `00_manual-designer-main.png` |
| Six vertical tool RadioButtons | Low density and does not match approved hierarchy | Icon+text Brush/Fill/Picker/Eraser/Rectangle/Replace group; wrap/overflow at Compact | `00_manual-designer-main.png` |
| Clear actions and always-open ToolHint occupy permanent space | Secondary operations compete with Board | Move clears and contextual help into toolbar overflow/Inspector context without hiding primary tools | `00_manual-designer-main.png` plus spec §§14,52 |
| Board shares row with both tool and palette columns | Board is too small | Board workspace owns all primary remaining area; only contextual Inspector may share width | `00_manual-designer-main.png` |
| `ManualBoardEditor` starts at fixed 600×600 and code uses 460/420 fallback/cap | Fixed values can waste large windows and crush compact windows | Square side from available viewport; labels hide before cell target is violated; internal scrolling for compact 10×10 | Main reference plus spec §§5–6 |
| Combined Palette + Display pane | Long scroll surface and no contextual focus | Inspector tabs: Palette, Validation, Display; render one panel at a time | `00_manual-designer-main.png`, `05_manual-designer-validation-panel.png` |
| Region swatches show mostly numbers/hex | Region identity is visually weak | Paint-tool Region grid/list with explicit Region labels, selected outline, selected Region card | `00_manual-designer-main.png` |
| Validation Expander below Board | Expanding reduces Board height | Validation Inspector plus bottom `N Errors · N Warnings` summary | `05_manual-designer-validation-panel.png` |
| Flat validation strings | Severity and Live/Full state are hard to scan | Separate Live Validation and Full Check sections, severity presentation, issue selection/focus | `05_manual-designer-validation-panel.png` |
| Display toggles permanently follow Palette | Secondary display state consumes Inspector space | Dedicated Display tab with Region Colors, Region IDs, X, Clue X, Grid, Validation Highlight | Main reference Inspector tabs plus spec §51 |
| Inline resize Border pushes editor down | Resize state competes with Board | Header N input opens intentional Resize Preview; shrink uses modal visual preview/impact | `02_manual-designer-resize-board-shrink-dialog.png` |
| Current shrink dialog is text only | Does not visualize retained/trimmed areas | Diagram of top-left kept area and right/bottom trimmed bands plus exact impact | `02_manual-designer-resize-board-shrink-dialog.png` |
| New dialog uses ComboBox and 230×230 preview | Conflicts with numeric-input rule and is larger than needed | NumberBox N with derived `N×N`, `N Regions`, `N X` summary | `01_manual-designer-new-level-dialog.png` |
| Generic unsaved ContentDialog | Correct actions but weak context/hierarchy | Save/Discard/Cancel dialog with level identity and explicit unsaved status | `04_manual-designer-unsaved-changes-dialog.png` |
| Save success uses page InfoBar row | Can consume layout height and lacks approved placement | Non-blocking success teaching-tip/InfoBar anchored near header, no acknowledgement | `03_manual-designer-save-success.png` |
| Compact switches whole screen among Board/Tools/Palette | Board disappears while editing secondary content | Board remains primary; Inspector collapsed by default and stacks below when opened | Spec §5.2 (no Compact reference image) |

---

## 4. Visual and layout analysis

### Layout relationships

- The 1672×941 main reference uses a roughly 232-pixel app navigation rail, leaving about 1440 pixels for Manual content. Within Manual content, the Board workspace occupies approximately 74–76% and the Inspector approximately 24–26%. Translate this into star sizing plus an Inspector clamp, not literal pixels.
- The Inspector visual target is about 350 pixels in the reference; implementation follows the stricter spec: 260–320 DIP Wide and approximately 240–280 DIP Medium.
- The reference header surface is about 80 pixels high, the Mode/Tool row about 45–52 pixels, and the bottom command bar about 72–80 pixels. Implementation should use Auto rows, compact control heights, 12–16 DIP internal padding, and avoid fixed heights unless a minimum hit target requires one.
- Content gutters are visually 16–20 pixels; gaps between header/toolbar/workspace are about 10–14 pixels. Use the application's existing 8/12/16 spacing rhythm.
- Board and Inspector are separated by approximately 10–12 pixels. The Board grid is centered with generous but useful breathing room; no decorative card surrounds each toolbar group.

### Board

- The Board workspace is the dominant single surface. The grid remains square and centered within it.
- Wide: Board workspace and Inspector share one row; closing Inspector immediately returns its width to Board.
- Medium: use Inspector only when the computed Board workspace can preserve usable board size; otherwise use the stacked/collapsed state.
- Compact: Board stays first, Inspector is collapsed by default and opens below Board in document flow. It never uses overlay `SplitView` behavior.
- For 10×10 at 900×640, calculate Board content size before labels. Hide row/column labels in the smallest state, keep a target 32-DIP cell grid (320 DIP), and allow `BoardScroller` to scroll internally if vertical space cannot show the entire labeled chrome.

### Typography hierarchy

- Page title remains the shell's existing `TitleTextBlockStyle`; do not duplicate it inside the control.
- Inspector tab labels, Live Validation, Full Check, and selected Region title use `SubtitleTextBlockStyle` or semibold body text.
- Field labels use native TextBox/NumberBox `Header` typography.
- Tool/mode labels and normal body copy use default body text; shortcuts/tooltips are secondary.
- Counts use semibold body text, with errors/warnings expressed through text plus severity icon, not color alone.
- Secondary explanatory text uses existing `CaptionTextStyle` or native caption resource rather than new arbitrary font sizes.

### Surfaces and dividers

- Keep one subtle surface for the compact header, one primary Board workspace surface, and one Inspector surface. The toolbar and bottom command bar can remain flat with top/bottom divider strokes.
- Use dividers between Mode and Tool groups and between bottom command clusters. Do not wrap every button, counter, validation row, or palette subsection in a card.
- Validation issues may use a severity-tinted row/surface because it communicates state; use theme resources and opacity, not fixed dark-theme fills.
- Dialogs use native `ContentDialog` surfaces. Save success uses non-blocking `InfoBar`/teaching-tip style, not a modal.

### Colors and icons

- Use application/theme brushes and accent resources; remove hardcoded dirty-state fills from the new header.
- Region colors remain authored data and are the only intentional custom fills.
- Keep approved semantic labels even when the AI reference uses questionable glyphs. Use native icons where mapped; every icon-only control gets Tooltip and `AutomationProperties.Name`.
- The resize reference says “This action cannot be undone.” This conflicts with the approved spec and existing atomic resize history. Implementation must instead state that resize can be undone.

---

## 5. Responsive strategy

Define named XAML VisualStates in `ManualDesignerPanel.xaml` and keep a single `UpdateResponsiveLayout` entry point that selects the state from actual client width/height:

- `Wide` (≥1400 DIP): header in one compact row; horizontal toolbar; `BoardColumn=*`; Inspector `MinWidth=260`, `MaxWidth=320`; Inspector visible and user-collapsible.
- `Medium` (1100–1399 DIP): header may wrap to two rows; Inspector target 240–280 DIP. If available Board width/height cannot maintain the board minimum, select the same stacked/collapsed presentation used by Compact rather than shrinking all controls.
- `Compact` (900–1099 DIP): page-level vertical ScrollViewer; header and toolbar wrap to at most two rows; Inspector collapsed by default; when activated it appears below Board; secondary tools move to native overflow. Board/command bar remain before Inspector in reading and tab order.

`ManualBoardEditor` receives only the final square editor size and label-visibility state. Fit computes from `BoardScroller.ViewportWidth`/`ViewportHeight`; zoom multiplies the fit size; resizing the window re-fits only when current mode is Fit. Do not create a custom responsive engine or duplicate breakpoint state in Application.

---

## 6. Task Group A — Main Manual Designer first

### Task A1 — Manual Designer main responsive shell

#### Goal

Replace the current three-pane editor skeleton with a board-first shell containing only compact header, toolbar host, Board workspace, contextual Inspector container, and bottom command bar.

#### Files

- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml`
- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`
- Modify only if a style repeats three or more times: `src/App/Desktop/App.xaml`

#### Existing components to reuse

`EditorRoot`, `BoardHost`, `BoardScroller`, `BoardEditor`, existing header controls, bottom command buttons, `UpdateResponsiveLayout`, and theme resources.

#### Changes

- Rebuild `EditorRoot` rows as Header/Toolbar/Workspace/BottomCommand with Auto/Auto/*/Auto sizing.
- Remove `ToolsColumn` and the permanent left pane from the primary workspace. Add `InspectorHost` beside `BoardHost` with star Board width and clamped Inspector width.
- Move existing panel contents intact into temporary Inspector/toolbar hosts; do not redesign their internals yet.
- Add named `Wide`, `Medium`, and `Compact` VisualStates for side-by-side versus stacked/collapsed Inspector placement.
- Add an Inspector toggle state controlled by one `activeInspector` value (`Palette`, `Validation`, `Display`, or closed). This is presentation state only; the draft remains authoritative.
- Keep the bottom command bar outside any page scroll at Wide/Medium; at Compact preserve access to Undo/Redo/Fit/Check/Save while the document content scrolls.

#### Do not change

Draft logic, tool behavior, palette behavior, validation content, dialogs, resize behavior, save workflow, `ManualBoardEditor` drawing, or other app destinations.

#### Acceptance

- Board is the largest editor surface at 1400×800.
- Closing Inspector gives its width back to Board.
- No normal panel overlays Board.
- The shell reflows at 1099/1100 and 1399/1400 without clipped controls or whole-page horizontal scrolling.

#### Visual reference

`Manual_Design_UI/00_manual-designer-main.png`

#### Tests

Run `dotnet build src/App/Desktop/FarmDoku.Generator.Desktop.csproj -c Release --no-restore`. Launch the existing smoke at 900×640, 1366×768, and 1400×800 and inspect layout only; do not alter panel/dialog content acceptance yet.

#### Checkpoint

Commit message: `ui: establish responsive manual designer shell`. Retain screenshots `a1-manual-shell-900x640.png`, `a1-manual-shell-1366x768.png`, and `a1-manual-shell-1400x800.png`.

### Task A2 — Header + Board Size

#### Goal

Make all required editor identity, size, count, dirty, and New controls available in the compact header.

#### Files

- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml`
- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`
- Test: `src/App/Tests/Phase4FoundationTests.cs`

#### Existing components to reuse

`LevelName`, `ResizeTarget`, `BeginResize`, `ApplyResize`, `BoardCounter`, counters, `DirtyBadge`, `DirtyChanged`, `NewLevel`, `ManualLevelDraft.MinimumSize/MaximumSize`, and `PreviewResize`.

#### Changes

- Place Level Name, numeric Board Size `NumberBox`, derived `N × N`, Resize, Region/X/Clue counts, compact Saved/Unsaved text, and New in the header.
- Treat the NumberBox value as the transient proposed target size, separate from `ManualLevelDraft.Size`; keep that proposal in the existing control/code-behind presentation state rather than duplicating the draft in a new ViewModel.
- Keep NumberBox integer-only and validate against `ManualLevelDraft.MinimumSize`/`MaximumSize`. Editing a valid value must only update the proposed target and derived `N × N` display; it must neither mutate the draft nor open Resize Preview.
- Enable Resize only when the proposed target is valid and differs from the current draft size. Disable Resize when the values match or the proposal is invalid.
- Reset the proposed target to the current draft size after binding a different draft and after Apply Resize succeeds.
- Replace hardcoded dirty badge colors with theme-aware resources and text/state icon.
- Add under/over count copy to validation, not extra editable X/Region fields.

#### Do not change

Resize data semantics, required Region/X rule, repository format, name policy, New dialog layout, or Board drawing.

#### Acceptance

- Board Size is a NumberBox, never a size ComboBox.
- Header always shows N×N, Regions current/N, X current/N, Clue X, dirty state, and New.
- Typing a valid different size enables Resize but does not change the Board or open any preview; typing the current size disables Resize.
- Typing decimal/text/out-of-range values cannot enable or apply resize.
- Current board size remains unchanged until resize confirmation/apply.

#### Visual reference

`Manual_Design_UI/00_manual-designer-main.png`

#### Tests

Extend `ResizePreservesTopLeftReportsShrinkImpactAndIsOneUndoRedoAction` only if a missing boundary case is found; add focused assertions that sizes 4 and 11 are rejected and 5/10 are accepted. Run `dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --filter "FullyQualifiedName~Phase4FoundationTests"` and build Desktop.

#### Checkpoint

Commit message: `ui: add editable board size to manual header`. Capture header at 900×640 and 1400×800 with N=5 and N=10.

### Task A3 — Mode + Tool toolbar

#### Goal

Replace the vertical Mode/Tool column with the approved compact horizontal toolbar while preserving every command.

#### Files

- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml`
- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`
- Modify only for reusable toolbar styles: `src/App/Desktop/App.xaml`
- Test: `src/App/Tests/Phase4UiFoundationTests.cs`

#### Existing components to reuse

`RegionMode`, `XMode`, `ClueMode`, `BrushTool`, `FillTool`, `PickerTool`, `EraserTool`, `RectangleTool`, `ReplaceTool`, `LayerChanged`, `ToolChanged`, `PanelKeyDown`, `ConfirmClear`, and `ManualEditorInteraction`.

#### Changes

- Move three Mode selectors and six Tool selectors into one toolbar row above Workspace.
- Preserve current GroupName/Tag/event mappings so no editing logic is rewritten.
- Use approved icon+text semantics and selected state; keep labels visible at Wide/Medium.
- At Compact, wrap up to two rows and move Replace plus Clear actions into a native overflow/Flyout while Region/X Answer/Clue X/Brush remain directly accessible.
- Replace the always-open ToolHint InfoBar with a caption/tool-tip region that does not take a panel column.

#### Do not change

Pointer algorithms, keyboard shortcuts, atomic history behavior, layer rules, or icon dependencies.

#### Acceptance

- No left Tool column remains.
- All nine primary selectors invoke the same existing handlers.
- Keyboard shortcuts continue to synchronize visible selected state.
- Toolbar does not cover Board or exceed two rows at 900 DIP.

#### Visual reference

`Manual_Design_UI/00_manual-designer-main.png`

#### Tests

Run `dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --filter "FullyQualifiedName~Phase4UiFoundationTests"`; run Manual smoke and manually invoke each toolbar item once.

#### Checkpoint

Commit message: `ui: compact manual mode and tool toolbar`. Capture selected Region+Brush and X Answer modes.

### Task A4 — Board sizing and responsive behavior

#### Goal

Make the Board square, dominant, and usable across all acceptance sizes, including 10×10 at 900×640.

#### Files

- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml`
- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`
- Modify: `src/App/Desktop/Controls/ManualBoardEditor.cs`
- Modify smoke/capture only: `src/App/Desktop/MainWindow.xaml.cs`
- Test: `src/App/Tests/Phase4UiFoundationTests.cs`

#### Existing components to reuse

`BoardScroller`, `ResizeBoard`, `ManualDisplayOptions.Zoom/Fit`, `ManualBoardEditor.Metrics`, hover/pending overlays, `ResizeClientAsync`, `CaptureAsync`, and `ResizeForResponsiveSmoke`.

#### Changes

- Replace fixed 600/460/420 sizing with `min(available Board width, available Board height)` after subtracting actual Board chrome.
- Track Fit versus explicit zoom: viewport resize recomputes Fit; explicit zoom preserves the user's percentage and uses internal scrolling.
- Add a label-visibility input/property to `ManualBoardEditor`; hide row/column labels before reducing compact 10×10 cells below usable size.
- Preserve the existing hover/pending overlay update path; do not introduce a render framework.
- Add 1100×700 and 1920×1080 to `MainWindow` smoke captures and retain a dedicated 10×10 900×640 capture.

#### Do not change

Cell hit testing semantics, editor commands, Region/X/Clue rendering rules, zoom range, gameplay logic, or Inspector contents.

#### Acceptance

- Board remains square and centered.
- 10×10 is operable at 900×640; primary actions remain visible and Inspector does not overlay it.
- Board grows at 1920×1080 instead of leaving avoidable empty space.
- Closing Inspector increases Board workspace and Fit recomputes without jitter.

#### Visual reference

`Manual_Design_UI/00_manual-designer-main.png`

#### Tests

Add a pure sizing-policy test only if sizing logic is extracted into Application-neutral code; otherwise assert dimensions in `RunSmokeAsync`. Run focused Phase4 tests, Desktop build, and capture 900×640, 1100×700, 1366×768, 1400×800, 1920×1080.

#### Checkpoint

Commit message: `ui: make manual board viewport responsive`. **STOP CHECKPOINT A:** product owner compares the main screen against `00_manual-designer-main.png`; do not begin Group B until accepted.

---

## 7. Task Group B — Contextual Inspector panels

### Task B1 — Palette panel

#### Goal

Recompose existing palette behavior into the approved Palette Inspector tab.

#### Files

- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml`
- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`
- Reuse without semantic rewrite: `src/App/Desktop/Controls/CustomColorEditor.xaml`
- Reuse without semantic rewrite: `src/App/Desktop/Controls/CustomColorEditor.xaml.cs`
- Test: `src/App/Tests/Phase4UiFoundationTests.cs`

#### Existing components to reuse

`RegionPaletteGrid`, `DefaultPalette`, `CustomPalettePanel`, selected Region controls, `RenderPalette`, swatch handlers, `RegionPalette`, `CustomColorEditor`, and local preferences persistence.

#### Changes

- Put palette content under the active Palette Inspector tab and remove Display controls from this view.
- Present each Region as color plus explicit `Region N`; retain selected outline and automation name.
- Present default colors as a compact paint-tool grid; present custom colors as swatches plus Add/Custom Color and accessible remove actions.
- Keep a compact Selected Region section with Region number, normalized HEX/RGBA, and Edit Color action.
- Render only active Inspector content; switching tabs must retain palette and selected Region state.

#### Do not change

Region identity, color persistence format, preset protection, normalization/deduplication, custom color math, or draft history semantics.

#### Acceptance

- Palette resembles the reference hierarchy without card-wrapping every subsection.
- Default colors cannot be removed; custom colors persist and deduplicate.
- Region selection changes identity, while color change leaves RegionId unchanged.
- Palette open/close never overlays Board.

#### Visual reference

`Manual_Design_UI/00_manual-designer-main.png`

#### Tests

Run `Phase4UiFoundationTests.CustomPaletteNormalizesDeduplicatesAndProtectsPresets`, color synchronization theories, Desktop build, and Manual smoke custom-color flow.

#### Checkpoint

Commit message: `ui: rebuild manual palette inspector`. Capture `manual-palette.png`.

### Task B2 — Validation panel

#### Goal

Move validation into its Inspector tab and reduce the bottom bar to a clickable summary.

#### Files

- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml`
- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`
- Modify only for focused highlight state: `src/App/Desktop/Controls/ManualBoardEditor.cs`
- Test: `src/App/Tests/Phase4FoundationTests.cs`

#### Existing components to reuse

`shownIssues`, `latestCheck`, `ManualLevelValidator.ValidateLive`, `RunFullCheck`, `RenderValidation`, `ValidationSelected`, `BoardEditor.ShowIssues`, and `ManualValidationIssue` severity/cell/Region metadata.

#### Changes

- Delete the horizontal Validation Expander from the main layout.
- Add bottom summary text `N Errors · N Warnings`; clicking it selects/opens Validation Inspector.
- Separate Inspector into Live Validation and Full Check sections. Represent severity with icon+label+message; preserve exact existing issue messages.
- Show stale/not-run/running/passed/failed Full Check state derived from `latestCheck`, draft version, and `checking`.
- Retain issue click behavior and extend Board focus/highlight only where existing issue metadata identifies cell or Region.

#### Do not change

Validation rules, solver/checker, blocking-error definition, save eligibility, or issue data contracts.

#### Acceptance

- No validation surface consumes a horizontal row below Board.
- Summary is always readable and activates Validation Inspector.
- Editing invalidates prior Full Check presentation.
- Selecting an addressable issue focuses/highlights relevant Board content without modifying draft data.

#### Visual reference

`Manual_Design_UI/05_manual-designer-validation-panel.png`

#### Tests

Run focused live-validation/full-check tests in `Phase4FoundationTests`, Desktop build, and Manual smoke with valid, live-error, stale-full-check, and full-check-result states.

#### Checkpoint

Commit message: `ui: move manual validation into inspector`. Capture `manual-validation.png`.

### Task B3 — Display panel

#### Goal

Move all secondary visual controls into a dedicated Display Inspector tab.

#### Files

- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml`
- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`
- Modify: `src/App/Desktop/Controls/ManualBoardEditor.cs`
- Modify: `src/App/Application/ManualEditorInteraction.cs`
- Test: `src/App/Tests/Phase4UiFoundationTests.cs`

#### Existing components to reuse

`ManualDisplayOptions`, current ShowColors/ShowX/ShowClue/ShowGrid/ShowValidation toggles, `DisplayChanged`, `Refresh`, and hover details.

#### Changes

- Create Display Inspector content for Region Colors, Region IDs, X, Clue X, Grid, and Validation Highlight.
- Add only the missing `ShowRegionIds` presentation property to `ManualDisplayOptions`; render Region IDs without changing Region identity.
- Keep display state non-dirty and local to the editor session.
- Place hover/focused-cell details beneath Display options or in a compact status area without permanently enlarging Inspector.

#### Do not change

Draft state, saved document schema, Region IDs, gameplay, validation, or zoom semantics.

#### Acceptance

- All six required switches work independently.
- Toggling display options does not dirty draft or alter Undo history.
- Inspector can switch Palette→Validation→Display→closed without losing editor state or overlaying Board.

#### Visual reference

Inspector tabs in `00_manual-designer-main.png`; behavior source is spec §51.

#### Tests

Extend `DisplayStateClampsZoomAndNeverDirtiesDraft` for `ShowRegionIds`; run all `Phase4UiFoundationTests`, Desktop build, and visually inspect IDs at 5×5 and 10×10.

#### Checkpoint

Commit message: `ui: add contextual manual display inspector`. **STOP CHECKPOINT B:** verify all tabs/open/close/state retention before Group C.

---

## 8. Task Group C — Dialogs and transient states

### Task C1 — New Manual Level dialog

#### Goal

Rebuild New Level as a compact native dialog with numeric size and derived requirements.

#### Files

- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`
- Test: `src/App/Tests/Phase4FoundationTests.cs`

#### Existing components to reuse

`NewLevel`, `ConfirmLeaveAsync`, `LevelNamePolicy`, `ManualLevelDraft` constants/constructor, workspace document lookup, and existing warning InfoBar.

#### Changes

- Replace the dialog ComboBox and 230×230 board preview with a NumberBox using the application size constants.
- Update derived copy live: `Creates N × N Board · N Regions required · N X required`.
- Preserve duplicate-name lookup and keep the dialog open with inline warning on invalid input.
- Keep native Create/Cancel actions and unsaved guard.

#### Do not change

Name normalization/uniqueness, default draft semantics, repository access, or New unsaved behavior.

#### Acceptance

- Dialog uses Level Name and numeric Board Size only.
- Invalid name/size cannot create; valid Create yields the expected empty N×N draft.
- Derived counts update immediately and use X terminology.

#### Visual reference

`Manual_Design_UI/01_manual-designer-new-level-dialog.png`

#### Tests

Add focused size-boundary/name-policy assertions only where missing; run `Phase4FoundationTests`, Desktop build, and capture the dialog separately.

#### Checkpoint

Commit message: `ui: rebuild new manual level dialog`. Capture `manual-new.png`.

### Task C2 — Resize Board flow

#### Goal

Present Grow and Shrink resize previews without changing existing top-left/Undo semantics.

#### Files

- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml`
- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`
- Modify only for preview rendering reuse: `src/App/Desktop/Controls/ManualBoardEditor.cs`
- Test: `src/App/Tests/Phase4FoundationTests.cs`

#### Existing components to reuse

Header size input from A2, `BeginResize`, `UpdateResizeImpact`, `ApplyResize`, `ManualResizeImpact`, `PreviewResize`, `Resize`, Undo/Redo, and Board renderer.

#### Changes

- Remove the inline `ResizePanel` row from normal editor layout.
- Start Resize Preview only from explicit Resize activation (button or approved keyboard equivalent); NumberBox value changes must never invoke `BeginResize` or open a dialog.
- For grow, show a compact preview/confirmation that states top-left preservation and right/bottom unassigned additions; apply as one command.
- For shrink, construct a native ContentDialog matching the reference hierarchy: retained top-left diagram, hatched/tinted right and bottom trimmed areas, old→new size, cells removed, affected/removed Regions, X removed, Clue X removed, Cancel, Shrink Board.
- State explicitly that the operation can be undone; do not copy the reference's incorrect “cannot be undone” warning.
- After apply, clear stale Full Check, rebind Board/Palette, update counters/validation/dirty state, and keep draft temporarily invalid if necessary.

#### Do not change

`ManualLevelDraft.Resize` mapping, top-left anchor, Region remapping, validation rules, save blocking, or history mechanics.

#### Acceptance

- Grow preserves all old content and adds unassigned right/bottom cells.
- Shrink preview numbers equal `ManualResizeImpact` and visually distinguishes kept/trimmed areas.
- Resize Preview stays closed while the proposed target is edited and opens only after explicit Resize activation.
- Cancel leaves both the draft size and proposed target unchanged; successful Apply changes the draft size and synchronizes the proposed target to it.
- Resize is exactly one Undo action; Undo/Redo restore exact prior/applied state.

#### Visual reference

`Manual_Design_UI/02_manual-designer-resize-board-shrink-dialog.png`

#### Tests

Run and, if necessary, extend `ResizePreservesTopLeftReportsShrinkImpactAndIsOneUndoRedoAction`; add UI smoke assertions that editing target size alone does not resize/open Preview, Resize enablement follows target-versus-current equality, and dialog values match a known impact; build Desktop and capture shrink dialog.

#### Checkpoint

Commit message: `ui: rebuild manual resize preview flow`. Capture `manual-resize-shrink.png`.

### Task C3 — Unsaved Changes dialog

#### Goal

Give every Manual draft replacement/exit flow one consistent contextual Save/Discard/Cancel guard.

#### Files

- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`
- Modify integration only: `src/App/Desktop/MainWindow.xaml.cs`
- Test: `src/App/Tests/Phase4FoundationTests.cs`

#### Existing components to reuse

`ConfirmLeaveAsync`, `RunFullCheck(true)`, `NewLevel`, `LoadDocument`, `ChooseWorkspace`, `AppWindow.Closing`, dirty state, and existing ContentDialog actions.

#### Changes

- Recompose existing ContentDialog content to show level name and explicit unsaved status while retaining Save/Discard/Cancel results.
- Confirm each caller uses the same guard: New, Library open/replace, workspace change, and app close.
- Save path may continue only if full validation/save succeeds; failure/cancel leaves the draft and originating operation unchanged.
- Discard permits only the pending operation; it does not silently mark the draft saved.

#### Do not change

Repository/save semantics, workspace loading, app navigation beyond Manual guard integration, or validation rules.

#### Acceptance

- All four entry points display the same actions and preserve draft on Cancel.
- Save failure leaves Unsaved and blocks replacement/exit.
- Discard and Save success resume exactly the requested pending action.

#### Visual reference

`Manual_Design_UI/04_manual-designer-unsaved-changes-dialog.png`

#### Tests

Add the smallest test seam around guard outcomes only if needed; otherwise exercise all four paths in WinUI smoke. Run focused Phase4 tests and Desktop build; capture the dialog separately.

#### Checkpoint

Commit message: `ui: unify manual unsaved changes guard`. Capture `manual-unsaved.png`.

### Task C4 — Save feedback

#### Goal

Show success non-modally and keep failure visible without losing the draft.

#### Files

- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml`
- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`
- Test: `src/App/Tests/Phase4FoundationTests.cs`

#### Existing components to reuse

`RunFullCheck`, `ShowInfo`, `ShowWarning`, `ShowError`, `EditorMessage`, `RepositoryChanged`, `BindDraft`, and dirty-state rendering.

#### Changes

- Before changing any Saved/Unsaved transition, inspect and document the existing `CommitManual` plus `BindDraft`/dirty-checkpoint flow, including the order of repository commit, repository-change callback, draft rebind, and dirty reset.
- Present successful save as dismissible/non-blocking success feedback near the header, outside Board measurement; include saved identity/path summary without requiring acknowledgement.
- Preserve the existing repository/dirty-checkpoint semantics; do not invent new save transaction semantics in this UI task.
- Distinguish a pre-commit save failure from a UI reload/callback failure after a confirmed repository commit. A post-commit UI failure must not silently represent persisted data as though no save occurred; surface the synchronization/reload failure using the existing error path while preserving the truthful persistence state supported by the current flow.
- Keep validation-ready feedback distinct from actual save-success feedback.
- On blocking validation or failure before repository commit, keep the draft Unsaved and show actionable error/warning without covering Board.

#### Do not change

Full-check execution, `CommitManual`, document mapping, repository reload, dirty-checkpoint ownership, or error logging. Do not add a transaction/coordinator abstraction.

#### Acceptance

- Success feedback matches reference hierarchy and does not resize/cover Board.
- Saved state is clear immediately after a successful save.
- A failure before repository commit retains all draft data and Unsaved state.
- A confirmed repository commit followed by reload/callback failure reports the UI synchronization failure without falsely claiming that persistence did not occur.
- Task evidence records the pre-change `CommitManual` → callback/rebind → dirty-checkpoint sequence and confirms that the UI-only work preserved it.

#### Visual reference

`Manual_Design_UI/03_manual-designer-save-success.png`

#### Tests

Run manual save/name/content tests, Desktop build, and smoke save/reopen/failure behavior. Cover pre-commit failure separately from confirmed-commit/post-commit reload failure using the existing seams; capture success separately.

#### Checkpoint

Commit message: `ui: add non-blocking manual save feedback`. Capture `manual-save-success.png`. **STOP CHECKPOINT C:** review all four transient states before Group D.

---

## 9. Task Group D — Final Manual Designer acceptance

### Task D1 — Manual Designer full interaction regression

#### Goal

Prove the UI rebuild preserved every existing Manual editor operation.

#### Files

- Modify tests only if a regression case is absent: `src/App/Tests/Phase4FoundationTests.cs`
- Modify tests only if a UI interaction case is absent: `src/App/Tests/Phase4UiFoundationTests.cs`
- Modify smoke assertions only: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`

#### Existing components to reuse

All existing Phase4 tests and `RunSmokeAsync`.

#### Changes

- Build a focused acceptance matrix for Region/X Answer/Clue X; Brush/Fill/Picker/Eraser/Rectangle/Replace; Undo/Redo; Grow/Shrink; colors; live validation; Full Check; Save.
- Add only missing regression assertions; do not duplicate already-covered domain tests.
- Include keyboard cell navigation/action and automation-name checks in the real UI smoke.

##### Manual Validation Acceptance Matrix (mandatory)

Every row below is an independent acceptance case. For each row, verify the displayed severity and message, whether Save is eligible, and the affected-cell/Region highlight whenever the validator supplies a location. A row is not passed merely because it appears in the Inspector.

**Live Validation**

- [ ] **Unassigned cell** — Error; message `Every cell must belong to a Region.`; Save blocked; highlight every reported unassigned cell.
- [ ] **Region count < N** — Error; message reports `Missing {N - current} Region(s)` and the `Regions current/N` counter; Save blocked; highlight only if the existing validation result supplies affected cells/Region.
- [ ] **Region count > N** — Error; message reports `{current - N} Region(s) exceeds required count` and the `Regions current/N` counter; Save blocked; highlight only if the existing validation result supplies affected cells/Region.
- [ ] **X count < N** — Error; message reports `Missing {N - current} X` and the `X current/N` counter; Save blocked; highlight only if the existing validation result supplies affected cells.
- [ ] **X count > N** — Error; message reports `{current - N} X exceeds required count` and the `X current/N` counter; Save blocked; highlight only if the existing validation result supplies affected cells.
- [ ] **Two X in same row** — Error; message identifies the row and states that it contains 2 X Answers; Save blocked; highlight both X cells.
- [ ] **Two X in same column** — Error; message identifies the column and states that it contains 2 X Answers; Save blocked; highlight both X cells.
- [ ] **Two X in same Region** — Error; message identifies the Region and states that it contains 2 X Answers; Save blocked; highlight both X cells in that Region.
- [ ] **Disconnected Region** — Error; message identifies the Region as disconnected; Save blocked; highlight the disconnected Region cells reported by validation.
- [ ] **Clue X without X Answer** — Error; message `Clue X requires an X Answer in the same cell.`; Save blocked; highlight the invalid Clue X cell.

**Full Check**

- [ ] **0 solutions** — Error; message `Level has no valid solution.`; Save blocked; highlight only when the existing solver/validation result supplies a location.
- [ ] **Exactly 1 solution matching authored X** — valid unique-solution state with no solution Error; Save eligible only when Live Validation, current Full Check freshness, level name, and repository-name policy also pass; no error highlight.
- [ ] **More than 1 solution** — Error; message `Level has multiple valid solutions.`; Save blocked; highlight only when the existing solver/validation result supplies a location.
- [ ] **Authored X differs from the unique solver solution** — Error; message `Authored X Answers do not match the valid solution.`; Save blocked; highlight mismatching authored/solution cells when the existing result exposes their locations.

#### Do not change

Production behavior unless this acceptance task reproduces a concrete regression; any fix gets its own failing test and focused patch.

#### Acceptance

- Every matrix row passes once by focused automated test or deterministic UI smoke.
- All 14 Manual Validation Acceptance Matrix checkboxes have evidence for severity, message, Save eligibility, and applicable Board/Region highlight; D1 cannot pass with any unchecked row.
- No terminology shown to users says Cat.
- Accessibility names and focus behavior are verified for icon-only controls and Board keyboard navigation.

#### Visual reference

All six images for visible states; behavior source remains the specification.

#### Tests

Run `dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --filter "FullyQualifiedName~Phase4"` and fresh Manual UI smoke output. Record each matrix row against its focused test/smoke evidence; aggregate count-only rows may remain domain tests, while severity/message/Save/highlight projection must be covered by the deterministic UI smoke.

#### Checkpoint

Commit message: `test: cover rebuilt manual designer interactions`. Retain test transcript and `manual-ui-smoke.txt`.

### Task D2 — Responsive acceptance

#### Goal

Prove the completed Manual Designer meets every breakpoint and minimum-size rule.

#### Files

- Modify capture harness only: `src/App/Desktop/MainWindow.xaml.cs`
- Modify responsive UI only when a captured defect is reproduced: `src/App/Desktop/Controls/ManualDesignerPanel.xaml`
- Modify responsive code only when a captured defect is reproduced: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`

#### Existing components to reuse

`ResizeClientAsync`, `CaptureAsync`, Manual navigation selection, `ResizeForResponsiveSmoke`, and the A4 responsive states.

#### Changes

- Capture main, Inspector-open, and 10×10 Board states at 900×640, 1100×700, 1366×768, 1400×800, 1920×1080 DIP.
- Record actual root DIP size and PNG pixel size so DPI scaling is not mistaken for a breakpoint error.
- Inspect overlap, clipping, app-level horizontal scroll, Board usability, Inspector placement, and primary command access at each size.

#### Do not change

Other app screens, global shell breakpoints, gameplay, or business logic.

#### Acceptance

- All five sizes satisfy every item in spec §59.
- Compact Inspector stacks below Board; Medium chooses side/stack without crushing Board; Wide Inspector stays 260–320 DIP.
- 10×10 remains operable at 900×640.

#### Visual reference

`00_manual-designer-main.png` for hierarchy; spec §§5–6 and §59 for sizes.

#### Tests

Run Desktop Release build and the dedicated capture smoke; manually inspect every output at 100% scale.

#### Checkpoint

Commit message: `test: add manual responsive acceptance captures`. Retain a size manifest and 15 responsive PNGs.

### Task D3 — Visual comparison

#### Goal

Produce canonical visual evidence and list remaining visible differences before completion is declared.

#### Files

- Modify capture naming/state setup only: `src/App/Desktop/MainWindow.xaml.cs`
- Update verification record: `VERIFICATION.md`

#### Existing components to reuse

Existing RenderTargetBitmap capture helpers, final Manual UI states, and the six reference images.

#### Changes

- Capture canonical `manual-main`, `manual-palette`, `manual-validation`, `manual-new`, `manual-resize-shrink`, `manual-save-success`, and `manual-unsaved` images.
- Compare each side-by-side at equal displayed size against the actual underscore-named reference.
- Record differences in hierarchy, proportions, positioning, density, grouping, Board prominence, panel behavior, spacing, theme/platform rendering, and intentional semantic/icon corrections.
- Do not use pixel-perfect thresholds until approved golden images and masking rules exist.

##### Visual Blocking Rules

D3 fails if any structural mismatch below remains. Mark each checkbox only after confirming that the blocking condition is absent in the canonical main-screen evidence:

- [ ] No large vertical Tools pane remains on the left.
- [ ] Validation is not rendered as a large horizontal panel below the Board.
- [ ] Inspector does not overlay the Board.
- [ ] Board workspace is the largest primary content region.
- [ ] Toolbar occupies the same structural position as the reference: below the compact header and above the Board workspace.
- [ ] Mode and Tool controls retain the reference grouping: one compact Mode group followed by one compact Tool group.
- [ ] At Wide, Inspector is on the right of the Board workspace.
- [ ] Palette, Validation, and Display are mutually exclusive Inspector contents; they are not rendered simultaneously.
- [ ] Board is not reduced merely to preserve a secondary pane.
- [ ] Header control order has no material deviation from the reference/spec sequence: Level Name, Board Size/Resize, counts, Saved/Unsaved, New.

At Wide (`>=1400` DIP), the Board workspace must occupy the dominant share of available content width; Inspector must measure between 260 and 320 DIP; and the Board must remain square, centered, and use the maximum remaining usable workspace.

Permitted visual differences are limited to anti-aliasing, font rendering, system theme, native WinUI corner radius, icon glyph corrections required by the approved semantic map, and terminology/text corrections required by the specification. Major layout, placement, grouping, sizing, or visibility changes are never platform variation.

#### Do not change

Production UI during comparison except through a separately reviewed defect task; do not normalize away legitimate WinUI/system-theme differences.

#### Acceptance

- Seven canonical captures exist and correspond to the required states.
- Every visible difference is classified as acceptable platform variation, intentional spec correction, or blocking mismatch.
- Every Visual Blocking Rules checkbox is confirmed; D3 cannot pass while any structural mismatch remains.
- Wide evidence confirms Inspector width is 260–320 DIP and the square centered Board consumes the maximum remaining usable space.
- No blocking mismatch remains when Manual Designer is declared complete.

#### Visual reference

All six actual files under `Manual_Design_UI`; `manual-palette` shares `00_manual-designer-main.png`.

#### Tests

Run final Desktop Release build, focused Phase4 tests, fresh Manual smoke, and verify all expected image files are non-empty and independently openable.

#### Checkpoint

Commit message: `docs: record manual designer visual acceptance`. **STOP CHECKPOINT D:** product-owner sign-off is required before declaring the Manual Designer rebuild complete.

---

## 10. Test strategy

1. Keep behavioral tests in the existing Application test project; do not create a WinUI test framework.
2. Use `Phase4FoundationTests` for draft, resize, validation, save, and name/repository semantics.
3. Use `Phase4UiFoundationTests` for interaction-state, display-state, palette/color, and pure editor behavior.
4. Use real WinUI smoke only for XAML layout, ContentDialog/InfoBar behavior, keyboard focus, automation names, responsive client sizing, and screenshots.
5. At each task run the narrowest relevant test first, then Desktop build. At A/B/C stop checkpoints run all Phase4 tests and fresh Manual smoke.
6. Final commands:
   - `dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --filter "FullyQualifiedName~Phase4"`
   - `dotnet build src/App/Desktop/FarmDoku.Generator.Desktop.csproj -c Release --no-restore`
   - `dotnet run --project src/App/Desktop/FarmDoku.Generator.Desktop.csproj -c Release --no-build -- --smoke <fresh-evidence-folder> --exit`

## 11. Visual acceptance strategy

- Capture each state separately; never infer dialog/panel correctness from the main screenshot.
- Compare at equal visual scale, not raw pixel dimensions, because DPI can produce 1.25× physical pixels.
- Review in this order: Board prominence → primary layout proportions → Inspector placement → toolbar/header density → bottom commands → typography → spacing → icons/colors.
- Treat specification corrections as intentional differences: X terminology, approved icons, theme responsiveness, Undoable resize copy, and native WinUI rendering.
- Apply D3 Visual Blocking Rules before judging cosmetic differences. Structural mismatches always fail even when general hierarchy appears similar.
- Only anti-aliasing, font rendering, system theme, native WinUI corner radius, approved semantic icon corrections, and spec-required text corrections qualify as platform/intentional variation.
- Do not approve a screenshot if Board is smaller merely to preserve a secondary panel.
- Store final comparison notes beside canonical captures and link them from `VERIFICATION.md`.

## 12. Known risks

- `ManualDesignerPanel.xaml.cs` currently owns rendering, dialogs, responsive state, smoke, and save flow. The plan intentionally avoids a broad MVVM/refactor; careful task boundaries are required to prevent this file from becoming harder to maintain.
- `ManualBoardEditor.Draw` rebuilds bitmap/labels for several refresh paths. Hover already uses an overlay; implementation must avoid routing hover/focus back through full Draw. Performance optimization beyond measured regressions is out of scope.
- Medium state needs both width and remaining height. Width-only breakpoint selection can still crush Board at 1100×700.
- Compact 10×10 cannot preserve labels, 32-DIP cells, all chrome, and zero scrolling simultaneously at 900×640. The approved priority is: hide labels/secondary chrome, collapse Inspector, then use internal/page vertical scrolling.
- Full Check/save temporarily disables the whole panel. New Inspector feedback must still make running state and completion visible without enabling edits prematurely.
- `MainWindow` owns close/workspace/Library-open guards; C3 must verify asynchronous continuations so a failed save cannot resume the pending destructive navigation.
- Actual reference filenames differ from the prompt's expected names; automation must use the actual underscore filenames.

## 13. Explicit out-of-scope items

- Portable Core, solver, generator, difficulty, gameplay, repository, and `LevelDocument` redesign.
- Home, Auto Generator, Level Library, Analytics, or global app-shell redesign.
- New MVVM framework, responsive engine, render framework, theme package, icon package, or UI test framework.
- Pixel-identical reproduction of AI images or copying incorrect icons/domain labels.
- Manual-only document format or repository.
- Advanced arbitrary selection and unrelated deferred product features.
- Performance refactors without a measured regression from the rebuilt UI.

## Conflicts resolved by this plan

1. The resize reference says shrink cannot be undone; the specification and current business logic require one Undo/Redo action. The plan follows the specification.
2. The references are dark; the specification/project require system theme. The plan follows system theme while matching hierarchy and proportions.
3. Prompt filenames/order differ from files on disk. The plan maps by actual content and actual filename.
4. The main reference shows a permanently open Inspector at a wide window; Compact behavior has no image. The plan follows the specification: collapsed by default and stacked below Board.
5. Current New dialog and old editor use size lists; the specification requires numeric N. The plan replaces both with NumberBox controls using one application policy.

No decision currently requires additional product-owner approval. Product-owner visual approval is required at Stop Checkpoints A, B, C, and D.
