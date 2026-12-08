param([switch]$ForcePlaceholder)
$ErrorActionPreference = "Stop"
$RootDir = Split-Path -Parent $PSScriptRoot
$DistDir = Join-Path $RootDir "dist"
$StoreExe = Join-Path $DistDir "AutoSubStore.exe"
$ManifestSrc = Join-Path $RootDir "store\msix\AppxManifest.xml"
$AssetsSrc = Join-Path $RootDir "store\msix\Assets"

if (-not (Test-Path $StoreExe)) { throw "Missing $StoreExe. Run .\scripts\build.ps1 -Edition Store first." }
$ManifestText = Get-Content $ManifestSrc -Raw
if (-not $ForcePlaceholder -and $ManifestText -match "PLACEHOLDER") {
    throw "AppxManifest.xml still contains PLACEHOLDER notice. Reserve 'AutoSub by GrafiGrow' in Partner Center first."
}
$MakeAppx = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin\*\x64\makeappx.exe" -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -First 1
if (-not $MakeAppx) { throw "makeappx.exe not found" }

$StageDir = Join-Path $DistDir "msix-stage"
if (Test-Path $StageDir) { Remove-Item -Recurse -Force $StageDir }
New-Item -ItemType Directory -Force -Path (Join-Path $StageDir "Assets") | Out-Null
Copy-Item $StoreExe (Join-Path $StageDir "AutoSub.exe") -Force
Copy-Item $ManifestSrc (Join-Path $StageDir "AppxManifest.xml") -Force
Copy-Item "$AssetsSrc\*" (Join-Path $StageDir "Assets") -Force

$OutMsix = Join-Path $DistDir "AutoSubByGrafiGrow.msix"
if (Test-Path $OutMsix) { Remove-Item -Force $OutMsix }
& $MakeAppx.FullName pack /o /d $StageDir /p $OutMsix
if ($LASTEXITCODE -ne 0) { throw "makeappx failed" }
Write-Host "Packed: $OutMsix" -ForegroundColor Green
