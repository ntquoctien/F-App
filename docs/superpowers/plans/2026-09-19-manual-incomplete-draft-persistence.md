# Manual Incomplete Draft Persistence Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Persist an invalid Manual Designer board as an Incomplete draft that can be reopened without allowing it into playable/exportable completed-level flows.

**Architecture:** Add a Manual-only completion status and a separate raw draft snapshot to the document schema. Complete Manual documents retain current Full Check evidence; Incomplete documents retain resumable authoring state only. Repository, Library index, UI save/load behavior, and production consumers branch by completion state.

**Tech Stack:** .NET 8, C#, WinUI 3, System.Text.Json, xUnit.

**Spec:** `docs/superpowers/specs/2026-09-19-manual-incomplete-draft-design.md`

## Global Constraints

- Do not change gameplay rules, solver behavior, Auto Generator, or ReviewStatus semantics.
- Auto documents are always Complete. Existing schema-v3 documents migrate to Complete.
- Incomplete Manual levels are Library-visible and Manual Designer-reopenable only.
- Incomplete levels cannot supply production data, signatures, evaluation, gameplay/export input, or valid analytics.
- Save after a failed Full Check persists Incomplete; Save after a passing Full Check persists Complete.
- Preserve atomic repository writes and dirty-checkpoint semantics. Do not add packages.
- One Codex session executes one task only; update `MANUAL_DESIGNER_UI_PROGRESS.md` and save evidence before stopping. No `.git` commits are available.

## Review Focus

- Unassigned cells persist/reopen without solver evidence or `GetData()`. (Task 2)
- A Complete level made invalid becomes Incomplete rather than retaining stale evidence. (Task 3)
- A formerly Incomplete level can promote to Complete and regain duplicate checks. (Task 3)
- Schema-v3 data gets status defaults before strict decode. (Task 1)
- Library indexes Incomplete rows without calling production-only accessors. (Task 4)

---

## File structure

| File                                                       | Responsibility                                   |
| ---------------------------------------------------------- | ------------------------------------------------ |
| `src/App/Documents/ManualSnapshots.cs`                   | Raw resumable Manual draft snapshot.             |
| `src/App/Documents/LevelDocument.cs`                     | Completion status and state-specific validation. |
| `src/App/Documents/DocumentCodec.cs`                     | Schema-v3 to schema-v4 migration.                |
| `src/App/Application/ManualDesigner.cs`                  | Map/load raw drafts and certified candidates.    |
| `src/App/Application/DocumentRepository.cs`              | Commit either Manual status atomically.          |
| `src/App/Application/LibraryIndex.cs`                    | Safe Incomplete index projection.                |
| `src/App/Desktop/Controls/ManualDesignerPanel.xaml(.cs)` | Status and save feedback.                        |
| `src/App/Desktop/MainWindow.xaml.cs`                     | Library status/open/play gating.                 |
| `src/App/Tests/Phase3FoundationTests.cs`                 | Migration and Library tests.                     |
| `src/App/Tests/Phase4FoundationTests.cs`                 | Mapper/repository/promotion tests.               |
| `src/App/Tests/Phase4UiFoundationTests.cs`               | Status/save UI tests.                            |
| `src/App/Tests/StandaloneTests.cs`                       | Codec and repository regression tests.           |

### Task 1: Define and migrate the persisted completion contract

**Files:**

- Modify: `src/App/Documents/ManualSnapshots.cs`
- Modify: `src/App/Documents/LevelDocument.cs`
- Modify: `src/App/Documents/DocumentCodec.cs`
- Modify: `src/App/Tests/Phase3FoundationTests.cs`
- Modify: `src/App/Tests/StandaloneTests.cs`

**Produces:** `ManualCompletionStatus`, `ManualDraftSnapshot`, `LevelDocument.ManualCompletionStatus`, `LevelDocument.ManualDraft`, and `LevelDocument.IsIncompleteManual`.

- [ ] **Step 1: Write failing schema tests**

```csharp
[Fact]
public void Schema3ManualMigratesToComplete()
{
    var node = JsonNode.Parse(DocumentCodec.Encode(ValidManualDocument()))!.AsObject();
    node[nameof(LevelDocument.SchemaVersion)] = 3;
    node.Remove(nameof(LevelDocument.ManualCompletionStatus));
    node.Remove(nameof(LevelDocument.ManualDraft));
    Assert.Equal(ManualCompletionStatus.Complete,
        DocumentCodec.Decode(node.ToJsonString()).ManualCompletionStatus);
}

[Fact]
public void IncompleteManualRoundTripsWithoutSolverEvidence()
{
    var draft = IncompleteManualDocument();
    Assert.Null(DocumentCodec.Decode(DocumentCodec.Encode(draft)).ManualEvidence);
}
```

- [ ] **Step 2: Verify RED**

Run:

```powershell
dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --filter "FullyQualifiedName~Schema3ManualMigratesToComplete|FullyQualifiedName~IncompleteManualRoundTripsWithoutSolverEvidence"
```

Expected: FAIL because the completion properties and migration do not exist.

- [ ] **Step 3: Implement the minimal schema model**

```csharp
public enum ManualCompletionStatus { Incomplete, Complete }
public sealed class ManualDraftSnapshot
{
    public int BoardSize { get; set; }
    public int[] RegionIds { get; set; } = [];
    public List<CellPositionSnapshot> XAnswers { get; set; } = [];
    public List<CellPositionSnapshot> ClueX { get; set; } = [];
    public List<string> RegionDisplayColors { get; set; } = [];
    public string? OriginLevelId { get; set; }
}
```

Set schema version 4. Decode v3 by adding `Complete` and null `ManualDraft` before strict deserialize. Validate Complete Manual documents exactly as today; validate Incomplete documents for N 5–10, N² Region IDs, in-range X/Clue cells, Clue subset, N canonical colors, and a valid optional origin ID.

- [ ] **Step 4: Prevent incomplete production access**

```csharp
public bool IsIncompleteManual => AuthoringSource == AuthoringSource.Manual &&
    ManualCompletionStatus == ManualCompletionStatus.Incomplete;
```

Make `GetData`, `GetEvaluation`, `GetHumanSolve`, `GetDuplicateSignature`, `GetBlueprintId`, and `GetBlueprintFamily` throw `InvalidOperationException` for `IsIncompleteManual`.

- [ ] **Step 5: Verify GREEN and record evidence**

Run:

```powershell
dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --filter "FullyQualifiedName~Phase3FoundationTests|FullyQualifiedName~StandaloneTests"
```

Update progress and save output in `artifacts/manual-incomplete-draft/task-1/`. Stop for product-owner direction.

### Task 2: Map, persist and reopen raw Manual drafts

**Files:**

- Modify: `src/App/Application/ManualDesigner.cs`
- Modify: `src/App/Application/DocumentRepository.cs`
- Modify: `src/App/Tests/Phase4FoundationTests.cs`
- Modify: `src/App/Tests/StandaloneTests.cs`

**Consumes:** Task 1’s document fields. **Produces:** `ManualLevelDocumentMapper.CreateIncompleteCandidate(ManualLevelDraftSnapshot, string?)`.

- [ ] **Step 1: Write failing persistence tests**

```csharp
[Fact]
public void InvalidDraftCommitsAndReopensAsIncomplete()
{
    var source = new ManualLevelDraft(5, "Unfinished");
    var saved = Repo().CommitManual(ManualLevelDocumentMapper.CreateIncompleteCandidate(source.Snapshot()));
    var reopened = Repo().ReadAll().Single();
    Assert.Equal(ManualCompletionStatus.Incomplete, saved.ManualCompletionStatus);
    Assert.Equal(source.Snapshot().RegionIds, reopened.ManualDraft!.RegionIds);
}
```

- [ ] **Step 2: Verify RED**

Run:

```powershell
dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --filter "FullyQualifiedName~InvalidDraftCommitsAndReopensAsIncomplete"
```

Expected: FAIL because incomplete mapping and repository support are absent.

- [ ] **Step 3: Add separate candidate/load paths**

`CreateIncompleteCandidate` writes the raw snapshot, sets `Incomplete`, leaves `ManualEvidence` null and normalizes name/colors. Existing `CreateCandidate` keeps its `check.CanSave` guard, sets `Complete`, and leaves `ManualDraft` null. `ManualLevelDraft.FromDocument` reads `ManualDraft` for incomplete documents and `ManualEvidence` for complete documents, preserving edit index and origin ID.

- [ ] **Step 4: Preserve repository invariants**

`CommitManual` accepts either valid Manual state. Keep name uniqueness, index allocation, timestamps, revisions and atomic write behavior. Only invoke `GetDuplicateSignature()` for Complete candidates. Replacing a Complete level with an Incomplete one must remove stale `ManualEvidence`.

- [ ] **Step 5: Add and run promotion test**

```csharp
[Fact]
public void ValidSavePromotesIncompleteDraftToComplete()
{
    var first = Repo().CommitManual(ManualLevelDocumentMapper.CreateIncompleteCandidate(new ManualLevelDraft(5, "Promote").Snapshot()));
    var check = ManualLevelChecker.Check(ValidDraft("Promote").Snapshot(), Repo().ReadAll(), first.LevelIndex);
    var promoted = Repo().CommitManual(ManualLevelDocumentMapper.CreateCandidate(check), first.LevelIndex);
    Assert.Equal(ManualCompletionStatus.Complete, promoted.ManualCompletionStatus);
    Assert.NotNull(promoted.ManualEvidence);
    Assert.Null(promoted.ManualDraft);
}
```

Run:

```powershell
dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --filter "FullyQualifiedName~Phase4FoundationTests|FullyQualifiedName~StandaloneTests"
```

Update progress/evidence under `artifacts/manual-incomplete-draft/task-2/`. Stop for product-owner direction.

### Task 3: Save invalid work in Manual Designer and promote on valid save

**Files:**

- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml`
- Modify: `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`
- Modify: `src/App/Tests/Phase4FoundationTests.cs`
- Modify: `src/App/Tests/Phase4UiFoundationTests.cs`

**Consumes:** Task 2 mapper/load behavior. **Produces:** failed Full Check save persists Incomplete; passing Full Check save persists Complete.

- [ ] **Step 1: Write failing candidate-selection test**

```csharp
[Fact]
public void FailedFullCheckSaveSelectsIncompleteCandidate()
{
    var check = ManualLevelChecker.Check(new ManualLevelDraft(5, "Editing").Snapshot(), []);
    var candidate = check.CanSave ? ManualLevelDocumentMapper.CreateCandidate(check) :
        ManualLevelDocumentMapper.CreateIncompleteCandidate(check.Draft);
    Assert.Equal(ManualCompletionStatus.Incomplete, candidate.ManualCompletionStatus);
}
```

Add a UI foundation assertion that a loaded incomplete document renders `Incomplete`, while a loaded complete document renders `Saved`.

- [ ] **Step 2: Verify RED**

Run:

```powershell
dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --filter "FullyQualifiedName~FailedFullCheckSaveSelectsIncompleteCandidate|FullyQualifiedName~Phase4UiFoundationTests"
```

Expected: FAIL because `RunFullCheck(true)` only commits when `CanSave` is true.

- [ ] **Step 3: Change only the save branch**

```csharp
if (save)
{
    var candidate = check.CanSave ? ManualLevelDocumentMapper.CreateCandidate(check, current.OriginLevelId) :
        ManualLevelDocumentMapper.CreateIncompleteCandidate(check.Draft, current.OriginLevelId);
    saved = repo.CommitManual(candidate, current.EditingLevelIndex);
}
```

Keep Check Level non-persisting; keep version guards, `BindDraft` after commit and post-commit refresh error behavior unchanged.

- [ ] **Step 4: Use existing status/feedback surfaces**

Render `Incomplete` in `DirtyBadge` after loading a persisted incomplete document, and `Saved` for Complete. Add `ShowIncompleteDraftSaved` using `EditorMessage`: explain that the draft is persisted but cannot be played/exported until Full Check passes. Do not add a panel or dialog.

- [ ] **Step 5: Verify GREEN and capture**

Run:

```powershell
dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --filter "FullyQualifiedName~Phase4"
dotnet build src/App/Desktop/FarmDoku.Generator.Desktop.csproj -c Release -o artifacts/manual-incomplete-draft/task-3/build
& 'artifacts/manual-incomplete-draft/task-3/build/FarmDoku.Generator.exe' --smoke artifacts/manual-incomplete-draft/task-3/smoke --exit
```

Save invalid-save and valid-promotion captures under `artifacts/manual-incomplete-draft/task-3/`; update progress; stop for product-owner direction.

### Task 4: Index and reopen incomplete drafts safely in Library

**Files:**

- Modify: `src/App/Application/LibraryIndex.cs`
- Modify: `src/App/Desktop/MainWindow.xaml.cs`
- Modify: `src/App/Tests/Phase3FoundationTests.cs`
- Modify: `src/App/Tests/Phase4FoundationTests.cs`

**Consumes:** `LevelDocument.IsIncompleteManual`. **Produces:** completion-aware `LibraryIndexEntry` and Library presentation.

- [ ] **Step 1: Write failing Library tests**

```csharp
[Fact]
public void LibraryIndexesIncompleteDraftWithoutProductionMetrics()
{
    var saved = Repo().CommitManual(ManualLevelDocumentMapper.CreateIncompleteCandidate(new ManualLevelDraft(5, "Draft").Snapshot()));
    var entry = new LibraryRepositoryIndex(folder).Rebuild().Entries.Single(e => e.LevelIndex == saved.LevelIndex);
    Assert.Equal(ManualCompletionStatus.Incomplete, entry.ManualCompletionStatus);
    Assert.Equal(5, entry.Width);
    Assert.Equal("", entry.DuplicateSignature);
}
```

- [ ] **Step 2: Verify RED**

Run:

```powershell
dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --filter "FullyQualifiedName~LibraryIndexesIncompleteDraftWithoutProductionMetrics"
```

Expected: FAIL because `LibraryIndexEntry.From` currently accesses `GetData()` and `GetEvaluation()` unconditionally.

- [ ] **Step 3: Implement safe index projection**

Add status to `LibraryIndexEntry`, increase index schema version and validate enum values. For an incomplete entry, take size from `ManualDraft`, preserve identity/name/timestamps/source/review/tags, and use empty signature/blueprint/solver fields plus neutral score values. For a complete entry keep existing projection. Duplicate grouping remains restricted to non-empty signatures.

- [ ] **Step 4: Gate Library actions**

In the current `MainWindow.xaml.cs` Library row/detail/open flow, visibly label an incomplete Manual entry and route it to the existing Manual Designer loading path. Disable any playable/export action for that selected entry; do not hide it or change ReviewStatus.

- [ ] **Step 5: Verify GREEN and capture**

Run:

```powershell
dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --filter "FullyQualifiedName~Phase3FoundationTests|FullyQualifiedName~Phase4FoundationTests"
```

Capture an Incomplete Library row in `artifacts/manual-incomplete-draft/task-4/`, update progress, and stop for product-owner direction.

### Task 5: Full regression and Vietnamese documentation

**Files:**

- Modify: `MANUAL_DESIGNER_HUONG_DAN_SU_DUNG.txt`
- Modify: `MANUAL_DESIGNER_UI_PROGRESS.md`
- Modify: `VERIFICATION.md`
- Test: `src/App/Tests/Phase3FoundationTests.cs`
- Test: `src/App/Tests/Phase4FoundationTests.cs`
- Test: `src/App/Tests/Phase4UiFoundationTests.cs`
- Test: `src/App/Tests/StandaloneTests.cs`

- [ ] **Step 1: Write end-to-end regression**

```csharp
[Fact]
public void IncompleteDraftReopensPromotesAndDoesNotEnterDuplicateGroups()
{
    var invalid = Repo().CommitManual(ManualLevelDocumentMapper.CreateIncompleteCandidate(new ManualLevelDraft(5, "Resume").Snapshot()));
    Assert.Empty(new LibraryRepositoryIndex(folder).Rebuild().DuplicateGroups);
    var reopened = ManualLevelDraft.FromDocument(Repo().ReadAll().Single());
    var check = ManualLevelChecker.Check(ValidDraft(reopened.DisplayName).Snapshot(), Repo().ReadAll(), invalid.LevelIndex);
    var complete = Repo().CommitManual(ManualLevelDocumentMapper.CreateCandidate(check), invalid.LevelIndex);
    Assert.Equal(ManualCompletionStatus.Complete, complete.ManualCompletionStatus);
}
```

- [ ] **Step 2: Verify RED then complete only missing integration wiring**

Run:

```powershell
dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --filter "FullyQualifiedName~IncompleteDraftReopensPromotesAndDoesNotEnterDuplicateGroups"
```

Expected: FAIL until Tasks 1–4 are complete. Fix only the owning integration defect; do not broaden scope.

- [ ] **Step 3: Verify final build, tests and smoke**

Run:

```powershell
dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release
dotnet build src/App/Desktop/FarmDoku.Generator.Desktop.csproj -c Release -o artifacts/manual-incomplete-draft/task-5/build
& 'artifacts/manual-incomplete-draft/task-5/build/FarmDoku.Generator.exe' --smoke artifacts/manual-incomplete-draft/task-5/smoke --exit
```

Expected: PASS. Record any unrelated failure by exact test name in `VERIFICATION.md`.

- [ ] **Step 4: Document and stop for acceptance**

Add a Vietnamese guide section: invalid Save persists an Incomplete draft; it reopens from Library; it cannot play/export until a successful Full Check save promotes it. Record evidence paths in progress and verification files. Stop for product-owner acceptance.
