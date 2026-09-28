param(
    [string]$AppFolder = '',
    [string]$EvidenceFolder = (Join-Path ([IO.Path]::GetTempPath()) ('FarmDokuAcceptance-' + [Guid]::NewGuid().ToString('N'))),
    [switch]$Screenshot
)
$ErrorActionPreference = 'Stop'
if (!$AppFolder) {
    if (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'FarmDoku.Generator.exe')) { $AppFolder = $PSScriptRoot }
    else { $AppFolder = Join-Path $PSScriptRoot 'dist/FarmdokuGenerator' }
}
$source = (Resolve-Path -LiteralPath $AppFolder).Path
$evidence = [IO.Path]::GetFullPath($EvidenceFolder)
$copy = Join-Path $evidence 'FarmDokuGenerator'
$workspace = Join-Path $evidence 'Workspace'
if (Test-Path -LiteralPath $evidence) { throw 'Use a fresh evidence folder.' }
New-Item -ItemType Directory -Path $evidence | Out-Null
Copy-Item -LiteralPath $source -Destination $copy -Recurse
$exe = Join-Path $copy 'FarmDoku.Generator.exe'
$oldRoot = $env:DOTNET_ROOT
$oldLookup = $env:DOTNET_MULTILEVEL_LOOKUP
try {
    $env:DOTNET_ROOT = Join-Path $evidence 'no-installed-dotnet'
    $env:DOTNET_MULTILEVEL_LOOKUP = '0'
    for ($pass = 1; $pass -le 2; $pass++) {
        if ($pass -eq 2) {
            $reopenWorkspace = Join-Path $evidence 'ReopenWorkspace'
            $reopenLevels = Join-Path $reopenWorkspace 'Levels'
            New-Item -ItemType Directory -Path $reopenLevels | Out-Null
            Copy-Item -LiteralPath (Join-Path $workspace 'Levels/Level_001.json') -Destination $reopenLevels
            $workspace = $reopenWorkspace
        }
        $arguments = '--smoke "' + $workspace + '" --exit'
        $process = Start-Process -FilePath $exe -ArgumentList $arguments -WorkingDirectory $copy -WindowStyle Hidden -PassThru
        if (!$process.WaitForExit(60000)) { throw "Smoke $pass timed out; PID $($process.Id) retained for diagnosis." }
        if ($process.ExitCode -ne 0) { throw "Smoke process exited $($process.ExitCode)." }
        $failure = Join-Path $workspace 'winui-smoke-failure.txt'
        if (Test-Path -LiteralPath $failure) { throw [IO.File]::ReadAllText($failure) }
        $result = [IO.File]::ReadAllText((Join-Path $workspace 'winui-smoke.txt'))
        if (!$result.StartsWith('PASS ')) { throw 'Smoke marker missing.' }
        [IO.File]::WriteAllText((Join-Path $evidence "run-$pass.txt"), $result)
        Write-Output $result
    }
    if ($Screenshot) {
        Add-Type -AssemblyName System.Drawing
        Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class Phase2WindowCapture {
 [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr value);
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L,T,R,B; }
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
}
'@
        $process = Start-Process -FilePath $exe -ArgumentList ('--smoke "' + $workspace + '"') -WorkingDirectory $copy -WindowStyle Hidden -PassThru
        Start-Sleep -Seconds 4
        $process.Refresh()
        $handle = $process.MainWindowHandle
        if ($handle -eq [IntPtr]::Zero) { throw 'No WinUI window for capture.' }
        [Phase2WindowCapture]::ShowWindow($handle, 9) | Out-Null
        [Phase2WindowCapture]::SetForegroundWindow($handle) | Out-Null
        Start-Sleep -Seconds 1
        $oldDpi = [Phase2WindowCapture]::SetThreadDpiAwarenessContext([IntPtr](-4))
        $rect = New-Object Phase2WindowCapture+RECT
        [Phase2WindowCapture]::GetWindowRect($handle, [ref]$rect) | Out-Null
        $bitmap = New-Object Drawing.Bitmap ($rect.R - $rect.L), ($rect.B - $rect.T)
        $graphics = [Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.CopyFromScreen($rect.L, $rect.T, 0, 0, $bitmap.Size)
            $bitmap.Save((Join-Path $evidence 'winui.png'))
        } finally { $graphics.Dispose(); $bitmap.Dispose(); [Phase2WindowCapture]::SetThreadDpiAwarenessContext($oldDpi) | Out-Null }
        $process.CloseMainWindow() | Out-Null
        $process.WaitForExit(10000) | Out-Null
    }
    Write-Output "Evidence: $evidence"
    Write-Output 'Copied-folder smoke only. Clean-machine acceptance requires running this on a clean Windows x64 host.'
} finally {
    $env:DOTNET_ROOT = $oldRoot
    $env:DOTNET_MULTILEVEL_LOOKUP = $oldLookup
}
