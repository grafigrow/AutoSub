param(
    [int]$Count = 100
)
$ErrorActionPreference = "Stop"
$RootDir = Split-Path -Parent $PSScriptRoot
$ExePath = Join-Path $RootDir "dist\AutoSub.exe"
if (-not (Test-Path $ExePath)) { throw "Build AutoSub.exe first using .\scripts\build.ps1" }

$OutFile = Join-Path $RootDir "dist\GUMROAD-PRO-KEYS.txt"
$keys = for ($i = 1; $i -le $Count; $i++) {
    $seed = "gumroad-autosub-pro-2026-" + $i.ToString("0000")
    (& $ExePath --genkey $seed | Out-String).Trim()
}
$keys | Out-File -FilePath $OutFile -Encoding utf8
Write-Host "Generated $Count authentic AutoSub Pro keys into $OutFile (keep private / gitignored!)." -ForegroundColor Green
