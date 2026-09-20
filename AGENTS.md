# Development build policy

Never use `Build.cmd` as the normal UI iteration loop. `Build.cmd` is the full release/integration validation pipeline, not the default development build.

Choose the smallest validation that covers the change:

1. **XAML/UI-only** — with a verified Visual Studio live session, edit source, apply supported changes through that debugger, and observe the existing process. Otherwise build the Desktop project in Debug, then inspect it:
   ```powershell
   dotnet build src/App/Desktop/FarmDoku.Generator.Desktop.csproj -c Debug --no-restore
   Start-Process artifacts/FarmDoku.Generator.Desktop/bin/Debug/net8.0-windows10.0.19041.0/win-x64/FarmDoku.Generator.exe
   ```
   Use `--no-restore` only when restore state is valid; otherwise omit it from this targeted command. Close only the Debug development instance if it locks the output, rebuild, relaunch, and inspect.
2. **Desktop C#/ViewModel** — use a verified live session for supported method-body changes; otherwise use the targeted Debug Desktop build and only directly relevant tests.
3. **Portable Core** — build/test the affected Core path and run relevant parity validation; do not package a release just to validate Core work.
4. **Milestone/release** — run `Build.cmd` when full integration/release validation is needed, before distribution, or when explicitly requested.

For ordinary UI iteration, do not publish Release, replace `dist`, create ZIPs or hashes, or run the full regression/parity suites unless the change specifically requires them.

## Live development session (supported edits only)

The supported WinUI 3 Hot Reload host is Visual Studio, not `dotnet watch`, SSMS, or an arbitrary process attachment. Install/import `Farmdoku-App.vsconfig` with Visual Studio 2022 (17.8 or later for .NET 8), then open this exact checkout's `Farmdoku-App.sln` and start the Desktop project with **F5** in **Debug**. Do not use Ctrl+F5: it does not start the debugger required by XAML Hot Reload.

Before the first session, verify **Tools > Options > Debugging > XAML Hot Reload > Enable XAML Hot Reload** and **Enable Hot Reload and Edit and Continue when debugging** are enabled. Make one harmless external XAML edit before relying on the loop. If Visual Studio prompts, fails to detect the file, or requires repeated human application, record that result and use the targeted Debug fallback rather than calling the workflow automated.

After that session has been verified for this checkout, including a source-file edit made outside Visual Studio, the default supported loop is: `edit source externally → host detects the disk change → apply supported changes → observe the same running application → continue`. The host may auto-apply XAML changes or expose an explicit **Apply Code Changes** action (Alt+F10); only treat an edit as live when the host reports it applied and the running UI/behavior is observed. An edit being saved, a file extension, or a reused executable is not evidence that it applied.

Keep the Visual Studio Debug session open and use the same worktree as Codex. If the host reports restart required, the session is unavailable, the app fails, or a project/dependency/native change is involved, explain the reason, use the smallest targeted Debug rebuild/relaunch, and re-establish the live session. Never turn that fallback into `Build.cmd`.

The current Codex runtime has not verified an interactive Visual Studio live session or external-file detection. Until both are established, use the targeted Debug fallback above; do not claim that VisualCheck `-NoBuild` applies source changes to a running app.

For UI work, a successful Debug launch alone is not visual verification. Capture and inspect the real WinUI screenshot whenever practical:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\VisualCheck.ps1 -Screen Manual -Width 900 -Height 640 -NoBuild
```

Screenshot capture is separate from Hot Reload. For multiple screenshots after the same live edit or Debug build, use `-NoBuild` to capture additional screens or viewports. `-StandardViewports` captures 900×640, 1100×720, and 1400×900; `-AllScreens` captures Home, Auto, Library, Manual, and Analytics. Screenshots are under `artifacts/visual-check/` and report the actual client size if the host constrains a requested viewport.
