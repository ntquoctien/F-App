param([switch]$SkipTests)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $publish = Join-Path $PSScriptRoot 'dist/FarmdokuGenerator'
    foreach ($project in @('src/App/Desktop/FarmDoku.Generator.Desktop.csproj', 'src/App/Tests/FarmDoku.Generator.Tests.csproj', 'src/Parity/MeowDoku.Parity.csproj')) {
        dotnet restore $project --locked-mode
        if ($LASTEXITCODE) { throw "Restore failed: $project" }
    }
    if (!$SkipTests) {
        dotnet test src/App/Tests/FarmDoku.Generator.Tests.csproj -c Release --no-restore --logger 'trx;LogFileName=standalone.trx' --results-directory artifacts/test-results
        if ($LASTEXITCODE) { throw 'Standalone tests failed.' }
        dotnet run --project src/Parity/MeowDoku.Parity.csproj -c Release --no-restore -- tests/Fixtures/PortableParity
        if ($LASTEXITCODE) { throw 'Core parity failed.' }
    }
    if (Test-Path -LiteralPath $publish) { Remove-Item -LiteralPath $publish -Recurse -Force }
    dotnet publish src/App/Desktop/FarmDoku.Generator.Desktop.csproj -c Release -r win-x64 --self-contained true --no-restore -o $publish
    if ($LASTEXITCODE) { throw 'Publish failed. Close the running app and retry.' }
    Copy-Item -LiteralPath README.md,UI_SPEC.md,Acceptance.ps1 -Destination $publish
    Get-ChildItem -LiteralPath $publish -Recurse -File | Sort-Object FullName | ForEach-Object {
        $relative = $_.FullName.Substring($publish.Length)
        if ($relative.StartsWith('\')) { $relative = $relative.Substring(1) }
        $relative = $relative.Replace('\', '/')
        '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash, $relative
    } | Set-Content -LiteralPath (Join-Path $publish 'SHA256SUMS.txt') -Encoding ascii
    Compress-Archive -Path (Join-Path $publish '*') -DestinationPath dist/FarmdokuGenerator-win-x64.zip -Force
    (Get-FileHash -LiteralPath dist/FarmdokuGenerator-win-x64.zip -Algorithm SHA256).Hash |
        Set-Content -LiteralPath dist/FarmdokuGenerator-win-x64.zip.sha256 -Encoding ascii
    Write-Host "Build complete: $publish\FarmDoku.Generator.exe" -ForegroundColor Green
    Write-Host 'ZIP: dist/FarmdokuGenerator-win-x64.zip'
} finally { Pop-Location }
