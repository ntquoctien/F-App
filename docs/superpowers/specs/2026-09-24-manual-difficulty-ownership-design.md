# Manual Difficulty Ownership Design

## Goal

Make Manual Designer difficulty an explicit author choice. A draft can use
Unassigned (U) or R1--R4; only a finalized completed manual level requires
R1--R4. Full Check may suggest a difficulty but never assigns it.

## Scope and constraints

- Preserve gameplay, region, solution, uniqueness, Auto generation, TXT V1,
  Unity, colors, and X/Clue semantics.
- Reuse the existing Manual Designer validation messages and controls.
- Use the existing document persistence/migration path; old drafts missing the
  field become U.
- The TXT production writer keeps its current R1--R4 rule and only consumes
  completed ManualEvidence.

## Data and completion model

`ManualSelectedDifficulty` is an authoring enum: `Unassigned = 0`, `R1`--`R4`.
`ManualLevelDraft` owns it and includes it in its snapshot, undo/redo state,
resize preservation, and persisted `ManualDraftSnapshot`.

ManualEvidence remains completed data. Its `Data.ActualDifficulty` is set from
the selected value during finalization; U cannot be mapped into evidence.
Existing persisted drafts without the selected field migrate to U. Completed
documents retain their existing R1--R4 validation.

## Full Check

Structural validation, uniqueness, answer and clue validation remain blocking
for finalization. Human difficulty evaluation becomes optional: a successful
result is exposed as `SuggestedDifficulty`; an unavailable result creates an
informational/warning result rather than a structural failure. It never mutates
the draft selected value.

The Manual UI has separate actions:

- Save Draft persists the current draft regardless of U or evaluator outcome.
- Finalize runs completion validation and requires Selected Difficulty R1--R4,
  returning `Select Difficulty R1–R4 before finalizing this level.` for U.

Drafts are never eligible for TXT. The existing mapper continues to require
completed ManualEvidence; defensive validation rejects non-R1--R4 completion.

## UI

Add a `Level Difficulty` ComboBox to the existing Board Size / Resize header
row. It uses existing control styling and items U, R1, R2, R3, R4. Add a
secondary suggested-difficulty label near the validation/check feedback. The
selected control is the only editable difficulty control.

Selected value is retained over resize and document reopen. Resize clears only
the cached Full Check/suggestion because board content changed.

## Tests and verification

Focused tests cover new U draft defaults, selected persistence/reopen/resize,
Full Check non-mutation and unavailable suggestions, U finalization rejection,
R1--R4 finalization/export, and existing TXT behavior. After tests, build with
the repository-supported application build flow and run `VisualCheck.ps1` for
Manual at 900x640, 1100x720, and 1400x900; inspect the changed header row for
alignment, clipping, wrapping, and usable controls.
