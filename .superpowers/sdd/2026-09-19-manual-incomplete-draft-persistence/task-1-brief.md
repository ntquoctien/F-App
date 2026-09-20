# Task 1 brief — Define and migrate the persisted completion contract

Read this file first. It is the complete requirements for this task.

## Goal

Create the schema contract that permits a Manual level to be `Incomplete` with a raw resumable draft, while preserving the existing validation contract for a `Complete` Manual level.

## Files in scope

- `src/App/Documents/ManualSnapshots.cs`
- `src/App/Documents/LevelDocument.cs`
- `src/App/Documents/DocumentCodec.cs`
- `src/App/Tests/Phase3FoundationTests.cs`
- `src/App/Tests/StandaloneTests.cs`

Do not change application, repository, Library, Desktop UI or any other source file in this task.

## Required public contract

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

Add `ManualCompletionStatus`, `ManualDraft` and `IsIncompleteManual` to `LevelDocument`.

## Exact behavior

- Raise LevelDocument schema version from 3 to 4.
- Decode a v3 document by inserting `ManualCompletionStatus.Complete` and null `ManualDraft` before strict deserialization.
- Existing Auto and valid Manual documents remain Complete after migration.
- A Complete Manual document retains all existing validation requirements for `ManualEvidence` unchanged.
- An Incomplete Manual document requires `ManualDraft` and cannot have `ManualEvidence`.
- Validate Incomplete draft: size is 5 through 10; RegionIds count equals N×N; X/Clue coordinates are valid; Clue X is subset of X Answer; exactly N canonical region colors; optional origin ID is either null or nonblank.
- Auto documents cannot be Incomplete and cannot contain ManualDraft.
- `GetData`, `GetEvaluation`, `GetHumanSolve`, `GetDuplicateSignature`, `GetBlueprintId`, `GetBlueprintFamily` throw `InvalidOperationException` for an incomplete Manual document.
- No packages, no unrelated refactor.

## Test-first requirements

Before production edits, add focused xUnit tests proving:

1. A v3 Manual JSON without the new fields decodes as Complete.
2. A well-formed incomplete draft JSON round-trips without `ManualEvidence`.
3. Incomplete draft access to production data throws.
4. A malformed incomplete draft (wrong RegionIds length or Clue not subset) fails encoding/validation.

Run each new test first and report the expected failure. Then implement the smallest change and run:

```powershell
dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --filter "FullyQualifiedName~Phase3FoundationTests|FullyQualifiedName~StandaloneTests"
```

## Report

Write your full report to:
`.superpowers/sdd/2026-09-19-manual-incomplete-draft-persistence/task-1-report.md`

Report must list: exact files changed, each RED command/output summary, each GREEN command/output summary, test count/result, every decision, and self-review result. Return only `DONE`, `DONE_WITH_CONCERNS`, `NEEDS_CONTEXT`, or `BLOCKED`, followed by one-line test summary. Do not spawn agents. Do not modify progress ledger.
