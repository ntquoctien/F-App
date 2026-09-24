# Manual Difficulty Ownership Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Persist a designer-selected Manual difficulty, keep automatic difficulty as a non-blocking suggestion, and expose both correctly in Manual Designer.

**Architecture:** `ManualLevelDraft` owns a persisted selected value (`U`, R1--R4). `ManualLevelChecker` retains its human-solver result as optional suggestion, while the completion mapper requires a selected R1--R4 and writes that selected value into completed evidence. The existing TXT mapper continues to consume only completed evidence.

**Tech Stack:** .NET 8, existing document codec/schema migrations, WinUI 3/XAML, xUnit, System.Text.Json.

**Spec:** `docs/superpowers/specs/2026-09-24-manual-difficulty-ownership-design.md`

## Global Constraints

- Do not change generator, gameplay, region topology, solution/uniqueness, Auto behavior, TXT V1 contract, Unity, colors, X/Clue semantics, or Mini Playtest.
- U is draft-only; finalized ManualEvidence and production TXT difficulty remain R1--R4.
- Reuse existing Manual validation notifications and existing build/visual-check tooling.

## Review Focus

- Legacy draft JSON without the new property reopens as U.
- Saving an invalid/U draft persists authoring state without finalizing it.
- A selected R3 survives Full Check even when the human solver suggests R2.
- A Human solver inability does not turn into a structural failure or block draft save.
- Resize and undo/redo retain selected difficulty while invalidating only cached Full Check suggestion.

---

### Task 1: Persist selected Manual difficulty

**Files:**
- Modify: `src/App/Application/ManualDesigner.cs`
- Modify: `src/App/Documents/ManualSnapshots.cs`
- Modify: `src/App/Documents/DocumentCodec.cs`
- Modify: `src/App/Documents/LevelDocument.cs`
- Test: `src/App/Tests/Phase4FoundationTests.cs`

**Interfaces:**
- Produces `ManualSelectedDifficulty` with `Unassigned = 0`, R1--R4.
- Produces `ManualLevelDraft.SelectedDifficulty`, `SetSelectedDifficulty`, and snapshot persistence.

- [ ] **Step 1: Write failing persistence tests**

```csharp
[Fact]
public void NewDraftDefaultsToUnassignedAndReopenPreservesSelectedDifficulty()
{
    var draft = new ManualLevelDraft(5, "Difficulty");
    Assert.Equal(ManualSelectedDifficulty.Unassigned, draft.SelectedDifficulty);
    draft.SetSelectedDifficulty(ManualSelectedDifficulty.R3);
    var saved = Repo().CommitManual(ManualLevelDocumentMapper.CreateIncompleteCandidate(draft.Snapshot()));
    Assert.Equal(ManualSelectedDifficulty.R3, ManualLevelDraft.FromDocument(Assert.Single(Repo().ReadAll())).SelectedDifficulty);
}
```

- [ ] **Step 2: Run the focused test and verify it fails because selected difficulty does not exist**

Run: `dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Debug --no-restore --filter FullyQualifiedName~NewDraftDefaultsToUnassigned`

- [ ] **Step 3: Add the smallest model and schema migration**

Add the enum and selected property to the draft/state/snapshot records. Include it in capture, restore, equality, resize, document mapping and `ManualDraftSnapshot`. Advance the document schema once; migrate documents missing the property to `Unassigned`. Reject invalid enum values on document validation without assigning a fallback.

- [ ] **Step 4: Run the focused persistence tests**

Run: `dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Debug --no-restore --filter FullyQualifiedName~Phase4FoundationTests`

### Task 2: Separate Full Check suggestion from completion difficulty

**Files:**
- Modify: `src/App/Application/ManualDesigner.cs`
- Modify: `src/App/Documents/LevelDocument.cs`
- Test: `src/App/Tests/Phase4FoundationTests.cs`
- Test: `src/App/Tests/LevelTxtV1Tests.cs`

**Interfaces:**
- `ManualCheckResult.SuggestedDifficulty` is nullable/reference-only.
- `ManualLevelDocumentMapper.CreateCandidate` rejects selected U and maps selected R1--R4 into completed data.

- [ ] **Step 1: Write failing completion and suggestion tests**

```csharp
[Fact]
public void FullCheckDoesNotChangeSelectedDifficulty()
{
    var draft = ValidDraft("Selected");
    draft.SetSelectedDifficulty(ManualSelectedDifficulty.R3);
    var check = ManualLevelChecker.Check(draft.Snapshot(), []);
    Assert.Equal(ManualSelectedDifficulty.R3, check.Draft.SelectedDifficulty);
}

[Fact]
public void UnassignedDifficultyCannotCreateCompletedManualEvidence()
{
    var check = ManualLevelChecker.Check(ValidDraft("U").Snapshot(), []);
    Assert.Throws<InvalidOperationException>(() => ManualLevelDocumentMapper.CreateCandidate(check));
}
```

- [ ] **Step 2: Run them and verify the expected failure**

Run: `dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Debug --no-restore --filter "FullyQualifiedName~FullCheckDoesNotChangeSelectedDifficulty|FullyQualifiedName~UnassignedDifficultyCannotCreateCompletedManualEvidence"`

- [ ] **Step 3: Implement minimal non-blocking suggestion behavior**

Keep structural and uniqueness errors blocking. Preserve the human evaluation result as a nullable suggestion; if the evaluator cannot classify, record a warning/informational issue rather than returning a failed structural check. Make incomplete-candidate creation unconditional for Save Draft. Require selected R1--R4 in the completed mapper, write it as `ActualDifficulty`, and retain evidence validation R1--R4. Ensure a selected U cannot reach completed TXT mapper eligibility.

- [ ] **Step 4: Run focused completion/TXT tests**

Run: `dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Debug --no-restore --filter "FullyQualifiedName~Phase4FoundationTests|FullyQualifiedName~LevelTxtV1Tests"`

### Task 3: Add Manual Designer difficulty controls and workflow

**Files:**
- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml`
- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`
- Test: `src/App/Tests/Phase4FoundationTests.cs`

**Interfaces:**
- `DifficultySelectionChanged` calls `draft.SetSelectedDifficulty`.
- Save Draft calls incomplete-candidate persistence; Finalize calls Full Check then completed-candidate persistence.

- [ ] **Step 1: Add/update application-state tests first**

```csharp
[Fact]
public void ResizePreservesSelectedDifficulty()
{
    var draft = new ManualLevelDraft(6, "Resize");
    draft.SetSelectedDifficulty(ManualSelectedDifficulty.R4);
    draft.Resize(5);
    Assert.Equal(ManualSelectedDifficulty.R4, draft.SelectedDifficulty);
}
```

- [ ] **Step 2: Run it and verify it fails before the state support is added**

Run: `dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Debug --no-restore --filter FullyQualifiedName~ResizePreservesSelectedDifficulty`

- [ ] **Step 3: Update the top control row and handlers**

Place a `Level Difficulty` ComboBox after ResizeTarget/Resize in `HeaderFields`, with U then R1--R4, matching existing control height/spacing and `VerticalAlignment="Bottom"`. Add a secondary suggested label. Bind selected state in `BindDraft`; clear cached suggestion after resize; never overwrite selected state during Full Check. Rename the existing save action to Save Draft and add Finalize using the existing notification `InfoBar`, including `Select Difficulty R1–R4 before finalizing this level.` for U.

- [ ] **Step 4: Run focused Manual tests**

Run: `dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Debug --no-restore --filter "FullyQualifiedName~Phase4FoundationTests|FullyQualifiedName~LevelTxtV1Tests"`

### Task 4: Regression, build, and visual verification

**Files:**
- Modify only if the focused tests or visual check identify a task-scope defect.

- [ ] **Step 1: Run the required focused regressions**

Run: `dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Debug --no-restore --filter "FullyQualifiedName~Phase4FoundationTests|FullyQualifiedName~StandaloneTests|FullyQualifiedName~LevelTxtV1Tests"`

- [ ] **Step 2: Build the supported application output**

Inspect `Build.ps1` and invoke the repository-supported build/package command required for a manual-testable app. Record the exact command and resulting EXE/package path.

- [ ] **Step 3: Visually inspect the Manual screen**

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\VisualCheck.ps1 -Screen Manual -StandardViewports -NoBuild`

Inspect the generated 900x640, 1100x720, and 1400x900 PNGs: Board Size, Resize, and Level Difficulty must share a baseline, avoid clipping/overlap, and remain usable. If a task-scope layout defect is visible, make the smallest XAML correction and rerun this command.

- [ ] **Step 4: Build the smallest affected Desktop project after any visual correction**

Run: `dotnet build src/App/Desktop/FarmDoku.Generator.Desktop.csproj -c Debug --no-restore`
