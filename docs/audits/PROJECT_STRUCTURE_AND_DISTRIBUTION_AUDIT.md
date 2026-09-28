# Farmdoku Project Structure & Distribution Audit

Audit date: 2026-09-26. Scope: `D:\ASTeam\F-App`. This is an inventory and recommendation only; no cleanup, build, publish, or package was performed. Paths below are relative to the repository root. The working tree already contained modifications before this audit; those files were not edited here.

## 1. Executive summary

- The development repository has production code, build configuration, tests and **required golden fixtures**, active contracts, historical design/verification records, and large ignored outputs. Keep those roles separate.
- `FarmDoku.Generator.exe` is **not** a single-file app. The Desktop project sets `SelfContained=true`, `WindowsAppSDKSelfContained=true`, and `PublishSingleFile=false`. The safe distributable unit is a **clean, validated copy of the publish folder**, not the EXE alone.
- The present `dist/FarmdokuGenerator/` is **not yet a trustworthy Drive package**: it has 496 files, but its `SHA256SUMS.txt` lists EXE SHA-256 `E7A823D9…` while the current EXE hashes to `74167DED…`; the ZIP and ZIP checksum are dated 2026-09-20, older than the 2026-09-26 EXE. `README.md` and `Acceptance.ps1` are absent from the current folder despite `Build.ps1` intending to copy them. Do not upload either the current ZIP or the current folder as a verified release.
- The most immediate cleanup risk is treating all of `artifacts/` as disposable: its ignored 2.3 GB includes generated binaries/screenshots **and workspace `Levels/*.json`** that must be inspected before any later deletion. The tracked TXT V1 and parity fixtures are not disposable.
- No tracked filename with `(1)`, `(2)`, `copy`, `old`, or `backup` was found. There are semantic overlaps and stale documents, not proven byte-for-byte document duplicates.

## 2. Current repository tree

```text
F-App/
├── src/
│   ├── Core/                       portable generation, validation, solver
│   ├── App/
│   │   ├── Documents/              persisted level schema and codec
│   │   ├── Application/            repository, manual workflow, TXT export
│   │   ├── Desktop/                WinUI EXE and controls
│   │   ├── Tests/                  .NET tests and TXT V1 golden fixtures
│   │   ├── Benchmarks/             development benchmark tool
│   │   └── SchemaTool/             development schema tool
│   └── Parity/                      Core parity runner/shared checks
├── tests/Fixtures/PortableParity/  tracked Core golden corpus
├── scripts/VisualCheck.ps1         UI screenshot workflow
├── docs/superpowers/               completed plans/specs
├── Manual_Design_UI/               six tracked UI reference images
├── UI_Ex/                          five tracked UI reference images
├── .superpowers/                   tracked historical task state
├── .agents/, .playwright/          empty local directories; purpose unverified
├── artifacts/                     ignored build/test/visual output (~9,729 files; ~2.3 GB)
├── dist/                          ignored publish folder and older ZIP (~232 MB)
├── Farmdoku-App.sln, *.props, global.json, *.vsconfig
├── Build.ps1, Build.cmd, Acceptance.ps1, AGENTS.md, README.md
├── FARMDOKU_LEVEL_TXT_FORMAT_V1.md, other root documentation
└── SOURCE_ORIGIN.json, .gitignore, .gitattributes, codex, node, npm
```

`src/` contains 118 tracked files; `tests/` contains 80 tracked fixture files. `artifacts/` and `dist/` are ignored by `.gitignore` and contain no tracked files. The file counts above are observations, not an instruction to delete them.

## 3. Application architecture and references

| Area | Purpose and reference evidence | Placement assessment |
|---|---|---|
| `src/Core/` | `MeowDoku.Core.csproj`; referenced by Documents, Application, Desktop, tests, Parity, SchemaTool and Benchmarks. | Reasonable; portable gameplay source. |
| `src/App/Documents/` | `LevelDocument`, snapshots, `DocumentCodec`; referenced by Application and Desktop. | Reasonable; persistence/schema boundary. |
| `src/App/Application/` | `DocumentRepository`, `LibraryIndex`, Manual Designer model, `LevelTxtV1`; referenced by Desktop and tests. | Reasonable; application services and TXT export. |
| `src/App/Desktop/` | WinUI `App`, `MainWindow`, controls, preferences; the `WinExe` publish target. | Reasonable. No source assets were found misplaced in root. |
| `src/App/Tests/` | xUnit test project; `Fixtures/TxtV1E2E/` is read by `LevelTxtV1E2EFixtureTests.cs` via its repository path. | Keep fixture with tests. |
| `src/Parity/` + `tests/Fixtures/PortableParity/` | Parity executable; `Build.ps1` runs it against the 80-file golden corpus. Shared parity source is also linked into the test project. | Keep both; the corpus is required test data. |
| `src/App/Benchmarks/`, `src/App/SchemaTool/` | Separate development utilities, both included in `Farmdoku-App.sln`; not Desktop runtime dependencies. | Keep for development; not user distribution. |

`Farmdoku-App.sln` references eight projects: Core, Application, Documents, Desktop, Tests, SchemaTool, Parity, and LibraryBenchmarks. The project `packages.lock.json` files, `Directory.Build.props` files, `global.json`, manifest, and `Farmdoku-App.vsconfig` are build/development inputs, not user runtime files. The root `.gitignore` places build intermediates below ignored `artifacts/` and ignores `dist/`, `bin/`, `obj/`, `.vs/`, and parity `actual~/` output.

## 4. Documentation audit

| Documents | Status and recommendation | Evidence / caution |
|---|---|---|
| `FARMDOKU_LEVEL_TXT_FORMAT_V1.md` | **Current normative TXT V1 format contract — KEEP.** | Export audit names it as contract. Its introductory “no writer” language predates the implemented exporter; correct that contradiction in a later documentation task, without changing the V1 field contract in this audit. |
| `README.md`, `AGENTS.md` | **Current developer instructions — KEEP.** | README documents build/VisualCheck and links to Phase 3; AGENTS defines build policy. README is developer-facing, not a finished end-user quick start. |
| `UI_UX_DESIGN_SYSTEM.md`, `UI_UX_SCREEN_SPEC.md`, `UI_UX_TARGET_FLOWS.md` | **Approved design references — KEEP, REVIEW against current UI.** | They cross-reference one another and define responsive breakpoints; some screen behavior may have evolved since 2026-09-16. Move only as a linked set if later approved. |
| `MANUAL_DESIGNER_UI_UX_SPEC.md` | **Design reference — REVIEW.** | Tracked and cited by the implementation plan; current Manual workflow has since changed. Preserve as design evidence until reconciled. |
| `FARMDOKU_TXT_V1_EXPORT_MAPPING_AUDIT.md` | **Historical audit with some still-useful mapping — ARCHIVE candidate after refresh.** | It correctly reports exporter implementation, but line 80 says Manual difficulty is assigned by the check; current designer-owned difficulty behavior supersedes that sentence. |
| `MANUAL_DESIGNER_HUONG_DAN_SU_DUNG.txt` | **User-guide candidate, currently stale — REVIEW, do not ship yet.** | It describes Save/Full Check promoting to Complete, whereas current UI has separate Save Draft/Finalize and designer-selected difficulty. Referenced by verification and a plan. |
| `UI_SPEC.md` | **Historical 2026-09-15 source snapshot — REVIEW before archive.** | Describes four tabs, while the current app includes Home plus Auto, Manual, Library, Analytics. `Build.ps1` explicitly copies it into publish, so relocating it requires a coordinated later build-script decision. |
| `UI_UX_OVERHAUL_AUDIT.md`, `UI_PERFORMANCE_BASELINE.md` | **Historical audit/baseline — ARCHIVE candidates.** | Useful provenance, not current end-user instructions. `UI_UX_TARGET_FLOWS.md` cites the overhaul audit. |
| `MANUAL_DESIGNER_UI_IMPLEMENTATION_PLAN.md`, `MANUAL_DESIGNER_UI_PROGRESS.md` | **Completed execution plan/progress — ARCHIVE together.** | Progress says it is the plan's persistent state; the plan cites all six `Manual_Design_UI/` images. |
| `PHASE3_LEVEL_LIBRARY_IMPLEMENTATION.md`, `PHASE3_PROGRESS.md`, `PHASE4_RESEARCH_AND_DESIGN.md`, `PHASE4_PROGRESS.md` | **Historical phase records — ARCHIVE candidates as a linked group.** | Phase 3 record is linked from current README. Phase 4 progress explicitly predates later completed Manual/TXT work. |
| `VERIFICATION.md` | **Historical verification ledger — KEEP as evidence / ARCHIVE candidate after creating a current status document.** | Contains dated 2026-09-11 onward claims, not proof of the current 2026-09-26 publish. References UI image folders and Manual guide. |
| `docs/superpowers/{plans,specs}/`, `.superpowers/sdd/` | **Historical implementation plans and task state — ARCHIVE candidates.** | Not project runtime/build references; preserve plan/spec relationships and links when moving. |
| `Manual_Design_UI/` (6 PNG), `UI_Ex/` (5 PNG) | **Tracked design/acceptance references — ARCHIVE candidates with their citing docs, not disposable output.** | The Manual plan and verification ledger cite them; UI references are described as illustrative, not pixel-golden tests. |
| `SOURCE_ORIGIN.json` | **Provenance record — KEEP for development.** | README refers to Core extraction SHA-256 manifest. Not runtime input. |
| `src/App/Tests/Fixtures/TxtV1E2E/TXT_V1_E2E_FIXTURES.md` | **Active test fixture manifest — KEEP with its TXT files.** | It documents golden expected values; not general user documentation. |

No root Markdown should be moved by this audit. A later documentation pass should decide which approved design references remain normative after the latest Library and Manual UI changes.

## 5. Build and generated output audit

| Location | Current observation | Later treatment |
|---|---|---|
| `artifacts/<project>/bin`, `artifacts/<project>/obj` | Generated by `Directory.Build.props`; Debug/Release outputs and intermediates. | Regenerable. Never user-package them. |
| `artifacts/test-results/`, `artifacts/visual-check/`, `artifacts/manual-ui/`, `artifacts/ui*/`, `artifacts/phase*/`, `artifacts/D*-build*/` and other named run folders | Test reports, screenshots, temporary builds, smoke/performance/acceptance evidence. | Review retention needs; do not bundle into user package. Some contain `Workspace/Levels/*.json`, so inspect data before any cleanup. |
| `dist/FarmdokuGenerator/` | Current direct Release publish folder, 496 files / 88 immediate subdirectories; EXE timestamp 2026-09-26. | Treat as a **candidate** runtime tree only; current hashes and docs are inconsistent. Recreate/verify at release stage. |
| `dist/FarmdokuGenerator-win-x64.zip` and `.sha256` | 2026-09-20 output, older than current EXE. | Generated release artifacts, **stale; do not upload** as current build. |
| `dist/FarmdokuGenerator/SHA256SUMS.txt` | Current EXE checksum differs from listed checksum. | Generated manifest, **stale; do not use as verification**. |
| `src/App/Tests/Fixtures/TxtV1E2E/*.txt`, `tests/Fixtures/PortableParity/*.json` | Tracked fixture source, not generated output despite `.txt`/`.json` names. | KEEP; required by test/Parity execution. |

The top-level zero-byte tracked files `codex`, `node`, and `npm` are not referenced by project/build/test source searches. Their origin is unknown; review them before a future possible removal. Empty local `.agents/` and `.playwright/` have no tracked files; do not infer they are required source.

## 6. Runtime distribution dependency audit

Evidence: `src/App/Desktop/FarmDoku.Generator.Desktop.csproj` specifies `win-x64`, self-contained .NET and Windows App SDK, `WindowsPackageType=None`, and `PublishSingleFile=false`. `Build.ps1` publishes the Desktop project to `dist/FarmdokuGenerator/`, then copies documentation and creates hashes/ZIP. `Acceptance.ps1` copies the **whole app folder** for its no-installed-DOTNET smoke check. `VERIFICATION.md` records historical loads of Core/runtime/WinUI DLLs from that copied folder, but is not a clean-machine verification of the current build.

Observed publish tree: 496 files (258 `.dll`, 172 `.mui`, 43 `.winmd`, 8 `.json`, 3 `.pri`, 3 `.exe`, 4 `.pdb`, 2 `.png`, 1 `.html`, 1 `.md`, 1 `.txt`). It includes `FarmDoku.Generator.exe`, `FarmDoku.Generator.dll`, `FarmDoku.Generator.Application.dll`, `FarmDoku.Generator.Documents.dll`, `MeowDoku.Core.dll`, `.deps.json`, `.runtimeconfig.json`, `resources.pri`, Microsoft UI/Windows App SDK binaries and resources, .NET host/runtime/native files, and culture/resource subdirectories. Some auxiliary SDK files (for example `RestartAgent.exe`, `Microsoft.UI.Xaml/Assets/*`, and `workloads*.json`) may be SDK runtime assets; do **not** discard them based only on filenames. `.pdb` files are debugging symbols and not needed to launch the app. `SHA256SUMS.txt` and `UI_SPEC.md` are not runtime dependencies.

**Exact minimum safe-to-copy set today:** the **entire freshly produced and validated self-contained publish directory**, preserving relative subdirectories, plus a user-appropriate README when written. The EXE alone is insufficient. Static inspection does not establish the smallest removable subset of the bundled 490 non-PDB/non-document files; only controlled packaging and clean-machine acceptance can establish that. Until then, do not prune runtime binaries, `.mui`, `.winmd`, `.pri`, assets, or workload JSON. A future clean package can omit debug symbols and developer-only documents after acceptance verifies that omission. This audit does not claim that the current inconsistent `dist/` is release-ready.

User data is separate from runtime: `LocalPreferences.cs` defaults settings/logs to `%LOCALAPPDATA%\FarmDoku\Generator` and the level workspace to `Documents\FarmDokuWorkspace`. Neither `settings.json` nor an existing `Levels/` library is required inside a fresh app package. Never include a developer's local workspace by accident.

## 7. Possible duplicates / obsolete files

These are **candidates**, not deletion instructions. Confidence refers to redundancy/staleness, not safety of removal. Project, solution, build-script, test, runtime-path, and active-document references were checked where applicable.

| Candidate path | Probable superseding/related source | Why flagged | Confidence / dependency risk |
|---|---|---|---|
| `codex`, `node`, `npm` | Real developer tools installed separately | Tracked, zero bytes, no searched project/build/test references. | HIGH candidate; origin still REVIEW. |
| `PHASE3_PROGRESS.md` | `PHASE3_LEVEL_LIBRARY_IMPLEMENTATION.md` + current source | Completed progress summary overlaps implementation record. | HIGH; README links implementation record. |
| `PHASE4_PROGRESS.md` | Current Manual/TXT code and later docs | Explicitly stops at Stage 4.2; later work exists. | HIGH; referenced by Phase 4 design. |
| `MANUAL_DESIGNER_UI_PROGRESS.md` | Current UI/source + its implementation plan | Completed task-state log. | HIGH; keep with plan for archive. |
| `MANUAL_DESIGNER_UI_IMPLEMENTATION_PLAN.md` | Current UI/source and approved spec | Historical execution instructions, not runtime/build input. | MEDIUM; cites six image references. |
| `UI_SPEC.md` | Current `MainWindow`/Manual UI + approved UI/UX documents | 2026-09-15 snapshot describes older navigation. | HIGH staleness; **Build.ps1 copies it** and UI overhaul audit cites it. |
| `MANUAL_DESIGNER_HUONG_DAN_SU_DUNG.txt` | Current Manual Designer UI/behavior | Save/Finalize and difficulty guidance is older than current behavior. | HIGH staleness; verification/plan cite it. |
| `FARMDOKU_TXT_V1_EXPORT_MAPPING_AUDIT.md` | TXT V1 contract + current exporter/Manual model | Manual difficulty sentence is outdated; mapping audit is not the contract. | MEDIUM; contract references audit topic. |
| `UI_UX_OVERHAUL_AUDIT.md` | Approved target flows/design system/screen spec | Baseline audit predates later UI implementation. | MEDIUM; target flows cite it. |
| `UI_PERFORMANCE_BASELINE.md` | Current performance measurement, if later created | Dated baseline, not current performance promise. | MEDIUM; preserve measurement evidence. |
| `VERIFICATION.md` | A future current release-verification record | Several dated checkpoints, not current publish validation. | MEDIUM; README/other docs do not make it a runtime dependency. |
| `docs/superpowers/` and `.superpowers/sdd/` | Current source and approved contract docs | Old execution plans/task state. | MEDIUM; preserve internal cross-links as a group. |
| `Manual_Design_UI/`, `UI_Ex/` | Current UI screenshots from VisualCheck for present appearance | Reference/mockup images are historical, not runtime assets. | MEDIUM; actively cited by plan/verification, so archive together. |
| `dist/FarmdokuGenerator-win-x64.zip`, `.sha256`, `dist/FarmdokuGenerator/SHA256SUMS.txt` | Future release regenerated from current publish | ZIP predates EXE; listed EXE hash does not match. | HIGH stale generated output; never treat as a current package. |

There are **14 candidate groups** in this table, counting the three zero-byte files as one group. No exact-copy claim is made for semantically overlapping documents. `FARMDOKU_LEVEL_TXT_FORMAT_V1.md`, the E2E TXT files, and the parity goldens are explicitly **not** duplicate/obsolete candidates.

## 8. Master classification table

`Y`/`N` mean needed for the named role; `Maybe` means retain pending the stated check. Recommendation values are intentionally non-destructive.

| Path | Type | Purpose | Required for Dev | Required for Build | Required for Tests | Required for User Runtime | Current / Historical | Recommendation | Risk |
|---|---|---|---|---|---|---|---|---|---|
| `src/Core/**` | A SOURCE — REQUIRED | Portable gameplay/solver | Y | Y | Y | compiled DLL only | Current | KEEP | HIGH if moved without references |
| `src/App/Documents/**` | A SOURCE — REQUIRED | Schema, codec | Y | Y | Y | compiled DLL only | Current | KEEP | HIGH |
| `src/App/Application/**` | A SOURCE — REQUIRED | Repository, Manual, TXT service | Y | Y | Y | compiled DLL only | Current | KEEP | HIGH |
| `src/App/Desktop/**` | A SOURCE — REQUIRED | WinUI EXE, resources, manifest | Y | Y | Maybe | compiled output only | Current | KEEP | HIGH |
| `src/App/Benchmarks/**`, `src/App/SchemaTool/**` | C TEST — REQUIRED FOR DEVELOPMENT | Development/performance utilities | Y | Solution build | Maybe | N | Current | KEEP | MEDIUM: solution references |
| `src/Parity/**` | C TEST — REQUIRED FOR DEVELOPMENT | Parity runner/shared test code | Y | Release pipeline | Y | N | Current | KEEP | HIGH: test links source |
| `src/App/Tests/**` except fixtures | C TEST — REQUIRED FOR DEVELOPMENT | xUnit tests | Y | Release pipeline | Y | N | Current | KEEP | HIGH |
| `src/App/Tests/Fixtures/TxtV1E2E/**` | C TEST — REQUIRED FOR DEVELOPMENT | Two real TXT V1 golden files + manifest | Y | N | Y | N | Current | KEEP | HIGH: test path |
| `tests/Fixtures/PortableParity/**` | C TEST — REQUIRED FOR DEVELOPMENT | 80 golden/baseline JSON files | Y | Release parity | Y | N | Current | KEEP | HIGH: Build.ps1 path |
| `Farmdoku-App.sln`, `src/**/*.csproj` | B BUILD INFRASTRUCTURE — REQUIRED | Project graph | Y | Y | Y | N | Current | KEEP | HIGH |
| `.git/` | B BUILD INFRASTRUCTURE — REQUIRED | Version history/working-tree metadata | Y | N | N | N | Current | KEEP | HIGH: never put in user package |
| `Directory.Build.props`, `src/App/Directory.Build.props`, `global.json`, `src/**/packages.lock.json` | B BUILD INFRASTRUCTURE — REQUIRED | SDK, output, deterministic/locked restore | Y | Y | Y | N | Current | KEEP | HIGH |
| `Build.ps1`, `Build.cmd` | B BUILD INFRASTRUCTURE — REQUIRED | Release integration/package workflow | Y | Release | Release | N | Current | KEEP | HIGH |
| `Acceptance.ps1`, `scripts/VisualCheck.ps1` | C TEST — REQUIRED FOR DEVELOPMENT | Folder-app acceptance and UI captures | Y | Release validation | Y | N | Current | KEEP | MEDIUM: Build.ps1 copies Acceptance |
| `.gitignore`, `.gitattributes`, `Farmdoku-App.vsconfig` | B BUILD INFRASTRUCTURE — REQUIRED | Repo/IDE setup | Y | Maybe | N | N | Current | KEEP | MEDIUM |
| `AGENTS.md`, `README.md` | D ACTIVE DOCUMENTATION | Development/build policy | Y | README copied by Build.ps1 | N | README only after rewrite | Current | KEEP | MEDIUM: README is developer-focused |
| `FARMDOKU_LEVEL_TXT_FORMAT_V1.md` | D ACTIVE DOCUMENTATION | Normative exchange contract | Y | N | Reference | N | Current, intro stale | KEEP | HIGH if contract altered |
| `UI_UX_DESIGN_SYSTEM.md`, `UI_UX_SCREEN_SPEC.md`, `UI_UX_TARGET_FLOWS.md`, `MANUAL_DESIGNER_UI_UX_SPEC.md` | D ACTIVE DOCUMENTATION | Approved UI design references | Y | N | N | N | Approved, review currency | KEEP | MEDIUM: linked set |
| `FARMDOKU_TXT_V1_EXPORT_MAPPING_AUDIT.md`, `UI_UX_OVERHAUL_AUDIT.md`, `UI_PERFORMANCE_BASELINE.md` | E HISTORICAL / ARCHIVE DOCUMENTATION | Audits/baseline | Maybe | N | N | N | Historical/mixed | ARCHIVE | MEDIUM: cross-references |
| `PHASE3_*`, `PHASE4_*`, `MANUAL_DESIGNER_UI_IMPLEMENTATION_PLAN.md`, `MANUAL_DESIGNER_UI_PROGRESS.md`, `docs/superpowers/**`, `.superpowers/**` | E HISTORICAL / ARCHIVE DOCUMENTATION | Phase/task history | Maybe | N | N | N | Historical | ARCHIVE | MEDIUM: README/plan links |
| `VERIFICATION.md`, `SOURCE_ORIGIN.json` | E HISTORICAL / ARCHIVE DOCUMENTATION | Verification and Core provenance | Y | N | N | N | Historical evidence | KEEP | MEDIUM: do not discard provenance |
| `UI_SPEC.md` | J DUPLICATE / POSSIBLY OBSOLETE | Old UI snapshot | Maybe | Copied by Build.ps1 | N | N | Historical/stale | REVIEW | HIGH: build-script input |
| `MANUAL_DESIGNER_HUONG_DAN_SU_DUNG.txt` | G RELEASE DOCUMENTATION | Potential end-user Manual guide | Maybe | N | N | Not until updated | Stale | REVIEW | HIGH: inaccurate workflow |
| `Manual_Design_UI/**`, `UI_Ex/**` | E HISTORICAL / ARCHIVE DOCUMENTATION | Tracked UI references | Maybe | N | N | N | Historical references | ARCHIVE | MEDIUM: cited by docs |
| `.agents/`, `.playwright/`, `codex`, `node`, `npm` | K UNKNOWN — REVIEW REQUIRED | Empty dirs / zero-byte tracked files | Maybe | Not found | Not found | N | Unknown | REVIEW | LOW; confirm origin |
| `dist/FarmdokuGenerator/` runtime binaries/resources | F RELEASE RUNTIME | Self-contained WinUI folder app | N | Output | Acceptance input | Y as complete folder | Current output, unverified | USER PACKAGE | HIGH: keep structure, regenerate |
| `dist/FarmdokuGenerator/*.pdb` | H GENERATED BUILD OUTPUT | Debug symbols | N | Output | Diagnostic optional | N | Generated | GENERATED — DO NOT DISTRIBUTE | LOW after validation |
| `dist/FarmdokuGenerator/UI_SPEC.md`, `SHA256SUMS.txt` | H GENERATED BUILD OUTPUT | Copied doc / release manifest | N | Output | Verification only | N as runtime | Stale/older | REVIEW | HIGH: checksum mismatch |
| `dist/*.zip`, `dist/*.sha256` | H GENERATED BUILD OUTPUT | Release archive/hash | N | Output | Verification | Candidate only | Stale | REVIEW | HIGH: not current |
| `artifacts/<project>/{bin,obj}/**` | H GENERATED BUILD OUTPUT | Compiled/intermediate files | N | Generated | N | N | Generated | GENERATED — DO NOT DISTRIBUTE | LOW except locked process |
| `artifacts/**` test/visual/run output | I TEMP / DEBUG / VISUAL CHECK | Screenshots, TRX, smoke evidence, workspaces | Maybe | N | Historical evidence | N | Generated/mixed | REVIEW | HIGH: inspect `Levels/` before cleanup |
| `%LOCALAPPDATA%/FarmDoku/Generator`, `Documents/FarmDokuWorkspace` | K UNKNOWN — REVIEW REQUIRED (outside repo) | User settings/log and authored levels | N | N | N | Created at runtime, **not packaged** | User-owned | KEEP | CRITICAL: never cleanup as repo output |

## 9. Proposed end-user Drive contents

This is **inventory, not a package design or approval to distribute the present output**. The future package should be a newly validated `FarmdokuGenerator/` folder containing the publish output at unchanged relative paths and a short, accurate end-user guide. The current `Build.ps1` additionally produces a ZIP; it must be regenerated after validation.

| Item | Include in Drive User Package? | Reason |
|---|---|---|
| `FarmDoku.Generator.exe` | YES, inside full folder | Entry point; not sufficient alone. |
| Supporting `.dll`, `.mui`, `.winmd`, `.pri`, `.json`, native runtime files, resource subdirectories and SDK assets from fresh publish | YES, retain publish tree | Self-contained .NET/WinUI runtime and application dependencies; do not hand-prune. |
| Short user README / quick start | YES, after writing/checking | Current root README is primarily for developers; present publish folder lacks it. |
| User examples | OPTIONAL, separate from app runtime | Only if curated, non-private, and tested; none selected in this audit. |
| TXT V1 E2E fixtures | NO | Golden test data for Unity/EXE contract, not user levels. |
| `src/`, `.sln`, project/lock files | NO | Developer source/build inputs. |
| `src/App/Tests/`, `tests/`, Parity/Benchmarks/SchemaTool | NO | Development tests/tools. |
| `Build.ps1`, `Build.cmd`, `Acceptance.ps1`, `scripts/` | NO | Developer/release validation tools. |
| Active/historical architecture/design docs | NO | Developer documentation; use only an end-user guide. |
| `.pdb` debug symbols | NO | Diagnostics, not required to launch. |
| Settings, logs, screenshots, `artifacts/`, developer workspaces | NO | Local/test data; privacy and size risk. |
| Current `dist/*.zip`, `*.sha256`, `SHA256SUMS.txt` | NO, until regenerated | Currently stale/inconsistent. |

## 10. Developer repository versus user distribution

**Development repository:** source, eight-project solution, locked dependencies, build/acceptance scripts, active contracts, historical provenance, tests, and tracked golden fixtures. `artifacts/` and `dist/` are ignored outputs, not source.

**User distribution:** one clean, self-contained Windows x64 publish folder (or verified archive of that folder) plus simple user documentation. No source, tests, developer tools, local settings, authored workspace, debug symbols, or screenshot evidence. Folder structure matters because `PublishSingleFile=false` and Windows App SDK is bundled. A recipient does not need Visual Studio or a separate .NET SDK; clean-machine Windows validation remains necessary.

## 11. Risks and unknowns

1. **Release integrity — blocker:** current EXE, ZIP and hashes are different vintages. Never present the old ZIP/hash as verifying the current EXE. README/Acceptance are also absent from the current publish folder.
2. **True minimal DLL/resource subset — not verified:** static inspection proves the EXE alone is insufficient but not which individual SDK satellite/runtime files can be removed. Use an unpruned clean publish tree for the first Drive release.
3. **Clean-machine acceptance — pending:** historical `VERIFICATION.md` says its host had development tools. Test a newly assembled package on a clean Windows x64 environment, including first-run workspace creation and save/reopen, before publication.
4. **User data inside ignored artifacts:** some historical smoke folders contain `Workspace/Levels/*.json`. Review ownership and value before later cleanup; never apply a blanket deletion policy to `artifacts/` without this check.
5. **Documentation drift:** TXT V1 contract intro, TXT mapping audit, Manual guide, UI snapshot, and Phase 4 progress contain time-bound statements. Keep the normative TXT schema while correcting ancillary prose in a separate approved task.
6. **Cross-reference/build coupling:** `Build.ps1` copies `UI_SPEC.md`; README points to Phase 3 and `SOURCE_ORIGIN.json`; plans cite screenshots. Relocation requires link/script review. Nothing was moved.
7. **Unknown zero-byte root files/local dirs:** `codex`, `node`, `npm`, `.agents/`, `.playwright/` have no found project references, but origin was not established. REVIEW, not automatic removal.

## 12. Recommended cleanup sequence — proposal only

1. **Approve retention map and protect data.** Identify which ignored artifact workspaces contain authored levels or evidence worth keeping. Confirm unknown root files' origin.
2. **Correct current documentation before moving it.** Prepare a true user quick start; reconcile Manual guide, TXT intro/audit, and current UI behavior. Keep the TXT V1 schema normative.
3. **Archive linked historical groups.** Move phase plans/progress/audits and their cited images together only after updating references, README links, and the `UI_SPEC.md` copy decision in the build script.
4. **Review generated output retention.** Separate useful acceptance evidence from regenerable bin/obj/screenshots; only then approve any cleanup.
5. **Produce and validate a clean release.** Run the supported release pipeline when environment access allows, regenerate the folder, ZIP and hashes, check manifest consistency, and perform clean-machine acceptance. Do not reuse current stale ZIP.
6. **Assemble Drive distribution.** Include the verified complete runtime tree and concise user guide, excluding source/tests/debug/local data. This stage is explicitly **not performed** by this audit.
