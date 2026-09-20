# Farmdoku-App

## Development iteration vs. release validation

`Build.cmd` is the release/integration pipeline, not the normal edit-and-inspect loop. It restores projects, runs the Release test and parity suites, publishes a self-contained app, replaces `dist`, and produces the release ZIP and hashes.

For XAML-only UI changes, use a verified Visual Studio live session when one is active. Otherwise use the smallest Desktop Debug build, then launch its actual WinUI output:

```powershell
dotnet build src/App/Desktop/FarmDoku.Generator.Desktop.csproj -c Debug --no-restore
Start-Process artifacts/FarmDoku.Generator.Desktop/bin/Debug/net8.0-windows10.0.19041.0/win-x64/FarmDoku.Generator.exe
```

After a live session is verified, the normal supported UI loop is: `edit → apply supported change → observe running app → adjust`. The fallback is: `edit → targeted Debug build → launch → inspect → adjust`. Use `--no-restore` only while the existing restore state is valid; if it is not, omit that option from the same targeted Debug command. Do not run `Build.cmd`, publish Release, replace `dist`, generate ZIPs/hashes, or run full regression/parity suites for ordinary UI iteration.

## Live WinUI development

WinUI XAML and .NET Hot Reload require a Visual Studio Debugger session; `dotnet watch`, SSMS, and attaching to an arbitrary executable are not equivalent. Install Visual Studio 2022 17.8 or later using [Farmdoku-App.vsconfig](Farmdoku-App.vsconfig), open this checkout's `Farmdoku-App.sln`, select the Desktop project, and launch with **F5** in **Debug**. Keep that Debug session open while Codex edits the same checkout.

Before the first session, enable **Tools > Options > Debugging > XAML Hot Reload > Enable XAML Hot Reload** and **Enable Hot Reload and Edit and Continue when debugging**. Then demonstrate one harmless external Codex XAML edit in that exact session. After it succeeds, use the supported loop: edit source, let the host detect it, apply supported changes automatically or with **Apply Code Changes** (Alt+F10), and observe the existing process. Verify both the host result and the resulting UI/behavior before treating the edit as applied. C# code must be triggered again to observe a changed method body. If external file detection prompts or requires repeated human application, the live workflow is not verified; use the targeted Debug fallback.

Some changes require restart, including project/dependency/native changes and unsupported XAML/C# edits. If Visual Studio reports that, or no verified live session is available, use the targeted Debug fallback above, relaunch, and re-establish the session. Do not use `Build.cmd` as the fallback. VisualCheck `-NoBuild` reuses an executable for capture; it does not apply source changes to a running application.

Build decision hierarchy:

1. **XAML/UI-only** — verified live session for supported edits; otherwise targeted Debug Desktop build.
2. **Desktop C#/ViewModel** — verified live session for supported method-body edits; otherwise targeted Debug Desktop build plus directly relevant tests.
3. **Portable Core** — relevant Core build/tests/parity validation.
4. **Milestone/release** — `Build.cmd`.

For Desktop C#/ViewModel changes, use the verified live session for supported edits or the same targeted Debug build and directly relevant tests as fallback. For Portable Core changes, run the affected Core build/tests and relevant parity validation without release packaging. Run `Build.cmd` only for meaningful integration checkpoints, before release/distribution, or when explicitly requested.

## Fast UI Development

Build the Desktop project in Debug once, then capture the real WinUI client visual without `Build.cmd`:

```powershell
dotnet build src/App/Desktop/FarmDoku.Generator.Desktop.csproj -c Debug --no-restore
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\VisualCheck.ps1 -Screen Manual -Width 900 -Height 640 -NoBuild
```

Use `-StandardViewports -NoBuild` for 900×640, 1100×720, and 1400×900. Use `-AllScreens -Width 900 -Height 640 -NoBuild` for Home, Auto, Library, Manual, and Analytics. PNGs and per-capture result files are written to `artifacts/visual-check/`; the result records requested and actual client DIP size, because a display host may constrain the requested window.

## Visual Check

The app captures its real WinUI `Root` with `RenderTargetBitmap`, then exits automatically. It uses an isolated workspace below `artifacts/visual-check/`, so it does not read or modify user levels. Inspect the PNG before treating UI work as visually verified.

## Release Validation

`Build.cmd` remains the final integration/release path. Do not use it for ordinary UI capture or iteration.

**Phase 3 Level Library & Repository đã hoàn thành.** Đọc
`PHASE3_LEVEL_LIBRARY_IMPLEMENTATION.md` để xem kiến trúc, kiểm thử, benchmark và release.

Project source Ä‘á»™c láº­p vá»›i game Unity. Má»Ÿ thÆ° má»¥c nÃ y trong IDE Ä‘á»ƒ sá»­a code;
khÃ´ng cáº§n má»Ÿ hoáº·c giá»¯ project game á»Ÿ Ä‘Æ°á»ng dáº«n cÅ©.

## Sá»­a code vÃ  build

MÃ¡y láº­p trÃ¬nh cáº§n .NET SDK **8.0.423**, Ä‘Æ°á»£c pin báº±ng global.json.
ÄÃ³ng app Ä‘ang cháº¡y, rá»“i nháº¥p Ä‘Ãºp **Build.cmd** trong thÆ° má»¥c nÃ y.
Script cháº¡y tests + Core parity, publish báº£n Release vÃ  táº¡o ZIP.
Náº¿u cháº¡y trong terminal: `powershell -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1`.

Output:

- `dist/FarmdokuGenerator/FarmDoku.Generator.exe`
- `dist/FarmdokuGenerator-win-x64.zip`

Giá»¯ nguyÃªn cáº£ folder phÃ¡t hÃ nh hoáº·c giáº£i nÃ©n toÃ n bá»™ ZIP trÆ°á»›c khi cháº¡y EXE.
ÄÃ¢y váº«n lÃ  Folder App self-contained Windows x64, khÃ´ng pháº£i single-file EXE.
NgÆ°á»i dÃ¹ng app khÃ´ng cáº§n .NET SDK, Unity hoáº·c Windows App SDK cÃ i riÃªng.

## Source

- `src/Core`: toÃ n bá»™ PortableCore C#, biÃªn dá»‹ch thÃ nh MeowDoku.Core.
- `src/App/Desktop`: giao diá»‡n WinUI 3 vÃ  board preview.
- `src/App/Application`: cáº¥u hÃ¬nh, plan, batch vÃ  repository.
- `src/App/Documents`: schema JSON vÃ  DTO.
- `src/App/Tests`: standalone tests.
- `src/Parity` vÃ  `tests/Fixtures`: runner vÃ  golden corpus Ä‘á»ƒ kiá»ƒm thuáº­t toÃ¡n.
- `src/App/SchemaTool`: cÃ´ng cá»¥ sinh DTO tá»« public Core contracts khi cáº§n.
- `artifacts`: intermediate vÃ  test results; `dist`: báº£n phÃ¡t hÃ nh.

Táº¥t cáº£ ProjectReference vÃ  test fixtures Ä‘á»u náº±m trong project nÃ y. Core Ä‘Æ°á»£c
tÃ¡ch thÃ nh báº£n source local nguyÃªn tráº¡ng tá»« game, ghi SHA256 trong SOURCE_ORIGIN.json.
Tá»« thá»i Ä‘iá»ƒm tÃ¡ch, sá»­a source á»Ÿ Ä‘Ã¢y khÃ´ng tá»± sá»­a generator cá»§a game vÃ  ngÆ°á»£c láº¡i.
KhÃ´ng cÃ³ mirror, symlink hoáº·c Ä‘á»“ng bá»™ tá»± Ä‘á»™ng vá»›i game.

## DÃ¹ng á»©ng dá»¥ng

Chá»n workspace riÃªng, vÃ­ dá»¥ D:\FarmdokuWorkspace. Chá»n size/tier/count/seed,
Preview plan rá»“i Generate & save. JSON Ä‘Æ°á»£c lÆ°u trong workspace/Levels, tÃ¡ch
khá»i source vÃ  dist; build láº¡i khÃ´ng ghi Ä‘Ã¨ cÃ¡c level Ä‘Ã³.

Cháº¡y `Acceptance.ps1` Ä‘á»ƒ smoke báº£n phÃ¡t hÃ nh. Náº¿u script náº±m trong folder app,
nÃ³ tá»± dÃ¹ng EXE bÃªn cáº¡nh. Test táº¡o workspace temp riÃªng vÃ  cháº¡y hai process.
Clean-machine acceptance váº«n cáº§n kiá»ƒm trÃªn Windows x64 sáº¡ch; smoke trÃªn mÃ¡y
phÃ¡t triá»ƒn khÃ´ng Ä‘Æ°á»£c coi lÃ  clean-machine pass.
