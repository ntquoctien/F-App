# Manual Designer: Incomplete Draft Persistence Design

## Goal

Allow a Manual Designer user to save unfinished work before leaving the
application. A saved unfinished level must be marked **Incomplete**, can be
opened again in Manual Designer, and must never be treated as a playable or
exportable level. A level becomes **Complete** only after a successful Full
Check and save.

## Confirmed product decisions

- A Manual level with live-validation errors or Full Check errors can be saved.
- The persisted flag is independent of `ReviewStatus`.
- Incomplete levels are visible in the Library so the author can reopen them.
- Incomplete levels are excluded from gameplay, export, duplicate-content
  production checks, and valid-level analytics.
- Existing Auto levels and existing valid Manual levels remain Complete.

## Data model

Introduce `ManualCompletionStatus` with `Incomplete` and `Complete` values.
It applies only to Manual documents; Auto documents must remain Complete.

Add a separate `ManualDraftSnapshot` to `LevelDocument`. It persists the raw
authoring state needed to resume an unfinished level:

- Board size
- Region IDs, including unassigned cells
- X Answer positions
- Clue X positions
- Region display colors
- origin level ID when the draft was created as a copy

`ManualEvidence` remains the completion evidence and is required only for a
Complete Manual document. It continues to contain the valid generated data,
solver evidence, evaluation and canonical signature. It is deliberately not
relaxed to represent incomplete data.

Schema version increments from 3 to 4. `DocumentCodec.Decode` migrates every
existing document to `Complete`; existing Manual documents retain their
current `ManualEvidence`. New strict decoding requires the new fields.

## Validation and repository behavior

`LevelDocument.Validate` branches by source and completion state:

- Auto: Complete only; existing validation unchanged.
- Manual / Complete: existing full Manual evidence validation unchanged.
- Manual / Incomplete: requires a well-formed `ManualDraftSnapshot`, valid
  board-size range and raw array bounds. It does not require a unique solver
  solution, complete Regions, complete X Answers, evaluation or signature.

`GetData`, evaluation, duplicate signature and other production-only accessors
must reject Incomplete documents rather than returning partial data. Consumers
that enumerate level documents must filter Incomplete entries before invoking
those accessors.

`DocumentRepository.CommitManual` continues to own identity, revision,
timestamps, name uniqueness and atomic file writes. For an Incomplete draft it
must skip duplicate-content checking because no valid canonical content exists.
For a Complete level it preserves the current duplicate and evidence checks.

## Manual Designer behavior

Replace the current "Save only when `check.CanSave`" branch with one save
operation that always first runs Full Check:

- `check.CanSave == true`: map the checked draft to a Complete candidate;
  persist it; rebind the returned document; display normal success feedback.
- `check.CanSave == false`: map the current draft to an Incomplete candidate;
  persist it; rebind the returned document; display "Draft saved — Incomplete"
  feedback while leaving validation issues visible.

The header shows `Incomplete` for a persisted incomplete draft and `Unsaved`
after subsequent changes. A successful completed save changes the status to
`Saved`/Complete. Existing unsaved-change prompts consider a persisted
Incomplete draft saved; they only prompt after edits made since that save.

`ManualLevelDraft.FromDocument` and the Manual Designer load flow select
`ManualDraftSnapshot` for Incomplete documents and existing `ManualEvidence`
for Complete documents. Copying an incomplete document creates a Manual draft
copy; it does not promote it to Complete.

## Library, analytics and export

Library index entries expose the completion status. The Library shows a clear
"Incomplete" badge and permits opening the document in Manual Designer.
Any code path that builds gameplay data, export entries, analytics based on
evaluation, or duplicate signatures filters incomplete documents first.
The level cannot be reviewed as a playable completed level until it passes
Full Check and is saved as Complete.

## Files expected to change

- `src/App/Documents/LevelDocument.cs`
- `src/App/Documents/ManualSnapshots.cs`
- `src/App/Documents/DocumentCodec.cs`
- `src/App/Application/ManualDesigner.cs`
- `src/App/Application/DocumentRepository.cs`
- `src/App/Application/LibraryIndex.cs`
- `src/App/Desktop/Controls/ManualDesignerPanel.xaml`
- `src/App/Desktop/Controls/ManualDesignerPanel.xaml.cs`
- `src/App/Desktop/MainWindow.xaml.cs`
- `src/App/Tests/Phase3FoundationTests.cs`
- `src/App/Tests/Phase4FoundationTests.cs`
- `src/App/Tests/Phase4UiFoundationTests.cs`
- `src/App/Tests/StandaloneTests.cs`

## Required tests

1. An invalid Manual draft maps, commits, decodes and reopens as Incomplete.
2. An Incomplete draft preserves Board, Region IDs, X Answers, Clue X and colors.
3. A valid Full Check maps and commits as Complete with current evidence rules.
4. Legacy schema-v3 Auto and Manual documents migrate to Complete.
5. Incomplete documents cannot provide production data/signature and are absent
   from gameplay/export/valid analytics inputs.
6. Library presents Incomplete status and reopens its draft in Manual Designer.
7. UI Save persists an invalid draft, clears dirty state and gives incomplete
   save feedback; a later valid save promotes it to Complete.
8. Existing valid Manual save, undo/redo, resize, unsaved guard and Full Check
   tests remain green.

## Out of scope

- Changing game rules or solver behavior.
- Making incomplete levels playable or exportable.
- Replacing the repository or document format beyond this backward-compatible
  schema migration.
- Changing Auto Generator, Home, Analytics design, or review workflow.
