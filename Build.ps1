param([switch]$SkipTests, [switch]$SkipRestore)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $dist = Join-Path $PSScriptRoot 'dist'
    $publish = Join-Path $dist 'FarmdokuGenerator'
    $stage = Join-Path $dist ('.FarmdokuGenerator-stage-' + [Guid]::NewGuid().ToString('N'))
    $previous = Join-Path $dist ('.FarmdokuGenerator-previous-' + [Guid]::NewGuid().ToString('N'))
    $zip = Join-Path $dist 'FarmdokuGenerator-win-x64.zip'
    $zipTemp = Join-Path $dist ('.FarmdokuGenerator-' + [Guid]::NewGuid().ToString('N') + '.zip')
    $hashTemp = $zipTemp + '.sha256'

    function Assert-DistPath([string]$path) {
        $full = [IO.Path]::GetFullPath($path)
        if (!$full.StartsWith(([IO.Path]::GetFullPath($dist).TrimEnd('\') + '\'), [StringComparison]::OrdinalIgnoreCase)) {
            throw "Release path is outside dist: $full"
        }
        if ((Test-Path -LiteralPath $full) -and ((Get-Item -LiteralPath $full -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Release path is redirected: $full"
        }
    }
    function Assert-EmptyLevelSaving([string]$folder) {
        $levels = Join-Path $folder 'LevelSaving'
        if (!(Test-Path -LiteralPath $levels)) { return }
        $item = Get-Item -LiteralPath $levels -Force
        if (!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Build stopped: $levels contains data or is redirected. Preserve user levels; move them to a separate installation before rebuilding dist."
        }
        foreach ($child in Get-ChildItem -LiteralPath $levels -Force) {
            if ($child.Name -eq 'Levels' -and $child.PSIsContainer -and
                !($child.Attributes -band [IO.FileAttributes]::ReparsePoint) -and
                !(Get-ChildItem -LiteralPath $child.FullName -Force | Select-Object -First 1)) { continue }
            if ($child.Name -eq '.generator.lock' -and !$child.PSIsContainer -and
                !($child.Attributes -band [IO.FileAttributes]::ReparsePoint) -and $child.Length -eq 0) { continue }
            throw "Build stopped: $levels contains data or is redirected. Preserve user levels; move them to a separate installation before rebuilding dist."
        }
    }

    if ((Test-Path -LiteralPath $dist) -and ((Get-Item -LiteralPath $dist -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Release directory is redirected: $dist"
    }
    New-Item -ItemType Directory -Force -Path $dist | Out-Null
    foreach ($path in @($publish, $stage, $previous)) { Assert-DistPath $path }
    Assert-EmptyLevelSaving $publish # Before restore, publish, or any replacement.

    if (!$SkipRestore) {
        foreach ($project in @('src/App/Desktop/FarmDoku.Generator.Desktop.csproj', 'src/App/Tests/FarmDoku.Generator.Tests.csproj', 'src/Parity/MeowDoku.Parity.csproj')) {
            dotnet restore $project --locked-mode
            if ($LASTEXITCODE) { throw "Restore failed: $project" }
        }
    }
    if (!$SkipTests) {
        dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --no-restore --logger 'trx;LogFileName=standalone.trx' --results-directory artifacts/test-results
        if ($LASTEXITCODE) { throw 'Standalone tests failed.' }
        dotnet run --project src/Parity/MeowDoku.Parity.csproj -c Release --no-restore -- tests/Fixtures/PortableParity
        if ($LASTEXITCODE) { throw 'Core parity failed.' }
    }

    try {
        dotnet publish src/App/Desktop/FarmDoku.Generator.Desktop.csproj -c Release -r win-x64 --self-contained true --no-restore -o $stage
        if ($LASTEXITCODE) { throw 'Publish failed. Close the running app and retry.' }
        Get-ChildItem -LiteralPath $stage -Recurse -File -Filter '*.pdb' | Remove-Item -Force
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'docs/HUONG_DAN_SU_DUNG.txt') -Destination $stage
        New-Item -ItemType Directory -Path (Join-Path $stage 'LevelSaving') | Out-Null
        if (!(Test-Path -LiteralPath (Join-Path $stage 'FarmDoku.Generator.exe'))) { throw 'Published EXE is missing.' }
        Get-ChildItem -LiteralPath $stage -Recurse -File | Sort-Object FullName | ForEach-Object {
            $relative = $_.FullName.Substring($stage.Length).TrimStart('\').Replace('\', '/')
            '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash, $relative
        } | Set-Content -LiteralPath (Join-Path $stage 'SHA256SUMS.txt') -Encoding ascii

        Assert-EmptyLevelSaving $publish # Recheck before replacing the old release.
        if (Test-Path -LiteralPath $publish) { Move-Item -LiteralPath $publish -Destination $previous }
        try { Move-Item -LiteralPath $stage -Destination $publish }
        catch {
            if (Test-Path -LiteralPath $previous) { Move-Item -LiteralPath $previous -Destination $publish }
            throw
        }

        Compress-Archive -Path $publish -DestinationPath $zipTemp
        (Get-FileHash -LiteralPath $zipTemp -Algorithm SHA256).Hash | Set-Content -LiteralPath $hashTemp -Encoding ascii
        Move-Item -LiteralPath $zipTemp -Destination $zip -Force
        Move-Item -LiteralPath $hashTemp -Destination ($zip + '.sha256') -Force

        if (Test-Path -LiteralPath $previous) {
            Assert-EmptyLevelSaving $previous
            Assert-DistPath $previous
            Remove-Item -LiteralPath $previous -Recurse -Force
        }
        Write-Host "Build complete: $publish\FarmDoku.Generator.exe" -ForegroundColor Green
        Write-Host "ZIP: $zip"
    } finally {
        foreach ($path in @($stage, $zipTemp, $hashTemp)) {
            if (Test-Path -LiteralPath $path) {
                Assert-DistPath $path
                if ((Get-Item -LiteralPath $path).PSIsContainer) { Assert-EmptyLevelSaving $path; Remove-Item -LiteralPath $path -Recurse -Force }
                else { Remove-Item -LiteralPath $path -Force }
            }
        }
    }
} finally { Pop-Location }
