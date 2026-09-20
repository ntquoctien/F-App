# SDD ledger — plan: docs/superpowers/plans/2026-09-19-manual-incomplete-draft-persistence.md

Workspace ruling: repository has no `.git`; task reports, reviews, test output and progress files are the durable record. No commits or git diff packages will be requested.

## Preflight interface scan

| Tasks | Shared file/interface | Finding |
|---|---|---|
| 1 → 2 | `LevelDocument` status/draft fields | Task 1 defines the contract consumed by Task 2. No conflict. |
| 1 → 4 | `LevelDocument.IsIncompleteManual` | Task 1 blocks production access; Task 4 must branch before calling accessors. No conflict. |
| 2 → 3 | Manual mapper/load and repository commit | Task 2 creates incomplete candidate/load support; Task 3 selects it in Save. No conflict. |
| 2 → 4 | repository-readable Incomplete document | Task 2 guarantees persistence; Task 4 projects it. No conflict. |
| 3 → 5 | Manual Designer save feedback | Task 5 only verifies/documents it. No conflict. |
| 4 → 5 | Library incomplete status | Task 5 only verifies/documents it. No conflict. |
| 1 | tests versus implementation | Test-first status/migration tests match schema additions. No conflict. |
| 2 | tests versus implementation | Persistence and promotion tests match mapper/repository additions. No conflict. |
| 3 | tests versus implementation | Candidate selection/status tests match save branch changes. No conflict. |
| 4 | tests versus implementation | Safe projection test matches index branch. No conflict. |
| 5 | tests versus implementation | End-to-end scenario matches prior interfaces. No conflict. |

## Rulings

- Ruling: execute only Task 1 in this Codex session — the approved Manual Designer execution budget requires one implementation task per session; cost if wrong: subsequent tasks wait for a new explicit user request.
- Ruling: use filesystem reports instead of git commits/diff packages — `.git` is absent; cost if wrong: review relies on exact changed-file content and test evidence rather than commit history.

Task 1: complete (no git repository; tests: focused 4/4 PASS; Phase3FoundationTests + StandaloneTests 48/48 PASS; evidence: `artifacts/manual-incomplete-draft/task-1/verification.md`)
Task 2: complete (no git repository; tests: focused 2/2 PASS; Phase4FoundationTests + StandaloneTests 51/51 PASS; evidence: `artifacts/manual-incomplete-draft/task-2/verification.md`)
Task 3: complete (no git repository; tests: focused/UI foundation 10/10 PASS; Phase4 27/27 PASS; Desktop build 0 errors; WinUI smoke PASS; evidence: `artifacts/manual-incomplete-draft/task-3/verification.md`)
Task 4: complete (no git repository; tests: focused persistence/Library/production 4/4 PASS; Desktop build 0 warnings/errors; evidence: `artifacts/manual-incomplete-draft/task-4/verification.md`)
Task 5: complete (no git repository; end-to-end regression 1/1 PASS; full Release suite 78/78 PASS; Desktop build 0 warnings/errors; WinUI smoke PASS; evidence: `artifacts/manual-incomplete-draft/task-5/verification.md`)
