param(
    [ValidateSet('Home', 'Auto', 'Library', 'Manual', 'Analytics')][string]$Screen = 'Home',
    [int]$Width = 900,
    [int]$Height = 640,
    [switch]$StandardViewports,
    [switch]$AllScreens,
    [switch]$NoBuild,
    [ValidateSet('none', 'selected', 'multi')][string]$LibraryState = 'none',
    [string]$Workspace
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'src/App/Desktop/FarmDoku.Generator.Desktop.csproj'
$exe = Join-Path $root 'artifacts/FarmDoku.Generator.Desktop/bin/Debug/net8.0-windows10.0.19041.0/win-x64/FarmDoku.Generator.exe'
$outputRoot = Join-Path $root 'artifacts/visual-check'

if (!$NoBuild) {
    & dotnet build $project -c Debug --no-restore
    if ($LASTEXITCODE) { throw 'Targeted Debug build failed.' }
}
if (!(Test-Path -LiteralPath $exe)) { throw "Debug executable not found: $exe" }

$screens = if ($AllScreens) { @('Home', 'Auto', 'Library', 'Manual', 'Analytics') } else { @($Screen) }
$viewports = if ($StandardViewports) {
    @([pscustomobject]@{ Width = 900; Height = 640 }, [pscustomobject]@{ Width = 1100; Height = 720 }, [pscustomobject]@{ Width = 1400; Height = 900 })
} else {
    @([pscustomobject]@{ Width = $Width; Height = $Height })
}
New-Item -ItemType Directory -Force -Path $outputRoot | Out-Null

foreach ($target in $screens) {
    foreach ($viewport in $viewports) {
        $suffix = if ($target -eq 'Library' -and $LibraryState -ne 'none') { "_$LibraryState" } else { '' }
        $png = Join-Path $outputRoot ("{0}{1}_{2}x{3}.png" -f $target, $suffix, $viewport.Width, $viewport.Height)
        $result = $png + '.result.txt'; $failure = $png + '.failure.txt'
        Remove-Item -LiteralPath $png, $result, $failure -Force -ErrorAction SilentlyContinue
        $visualArgs = '--visual-check --screen ' + $target + ' --width ' + $viewport.Width + ' --height ' + $viewport.Height + ' --output "' + $png + '" --exit'
        if ($target -eq 'Library') { $visualArgs += ' --library-state ' + $LibraryState }
        if ($Workspace) { $visualArgs += ' --workspace "' + $Workspace + '"' }
        $process = Start-Process -FilePath $exe -ArgumentList $visualArgs -WorkingDirectory (Split-Path $exe) -PassThru
        if (!$process.WaitForExit(30000)) { $process.Kill(); throw "Visual check timed out: $target $($viewport.Width)x$($viewport.Height) (PID $($process.Id))." }
        if ($process.ExitCode) { throw "Visual check exited $($process.ExitCode): $target $($viewport.Width)x$($viewport.Height)." }
        if (Test-Path -LiteralPath $failure) { throw [IO.File]::ReadAllText($failure) }
        if (!(Test-Path -LiteralPath $png) -or (Get-Item -LiteralPath $png).Length -eq 0) { throw "Visual check PNG missing: $png" }
        if (!(Test-Path -LiteralPath $result) -or ![IO.File]::ReadAllText($result).StartsWith('PASS ')) { throw "Visual check result missing: $png" }
        if ([IO.File]::ReadAllText($result) -match 'exactViewport=False') { Write-Warning ([IO.File]::ReadAllText($result)) }
        Write-Output $png
    }
}
