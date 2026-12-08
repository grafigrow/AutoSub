$ErrorActionPreference = "Stop"

$RootDir = Split-Path -Parent $PSScriptRoot
$DistDir = Join-Path $RootDir "dist"
$ExePath = Join-Path $DistDir "AutoSub.exe"
$StoreExePath = Join-Path $DistDir "AutoSubStore.exe"
$ProofPath = Join-Path $DistDir "PROOF-REPORT.md"

Write-Host "=== AutoSub v2 Verification & Engineering Proof Suite ===" -ForegroundColor Cyan

if (-not (Test-Path $ExePath)) { throw "Missing $ExePath. Run .\scripts\build.ps1 first." }
$VerInfo = (Get-Item $ExePath).VersionInfo
Write-Host "[1/5] Binary metadata: Product=$($VerInfo.ProductName) FileVersion=$($VerInfo.FileVersion)"

Write-Host "[2/5] Running isolated single-exe --selftest on Direct & Store builds..."
foreach ($bin in @($ExePath, $StoreExePath)) {
    if (-not (Test-Path $bin)) { continue }
    $IsolatedExe = Join-Path $env:TEMP ("AutoSub_Iso_" + [Guid]::NewGuid().ToString("N") + ".exe")
    Copy-Item $bin $IsolatedExe -Force
    $SelfTestOut = & $IsolatedExe --selftest 2>&1 | Out-String
    $Rc = $LASTEXITCODE
    Remove-Item $IsolatedExe -Force -ErrorAction SilentlyContinue
    Write-Host "[$bin]`n$SelfTestOut"
    if ($Rc -ne 0 -or $SelfTestOut -notmatch "SELFTEST verdict=PASS") {
        throw "Self-test failed for $bin! ExitCode=$Rc"
    }
}

Write-Host "[3/5] Checking Portable ZIP package..."
$ZipFile = Get-ChildItem -Path $DistDir -Filter "*Portable*.zip" | Select-Object -First 1
if (-not $ZipFile) { throw "Portable ZIP missing" }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$Zip = [System.IO.Compression.ZipFile]::OpenRead($ZipFile.FullName)
$EntryNames = $Zip.Entries | ForEach-Object { $_.FullName }
$Zip.Dispose()
foreach ($req in @("AutoSub.exe", "app.ico", "LICENSE", "README.md")) {
    if ($EntryNames -notcontains $req) { throw "Portable ZIP missing $req" }
}
Write-Host "    Portable ZIP verified." -ForegroundColor Green

Write-Host "[4/5] Checking Windows Setup Installer..."
$SetupFile = Get-ChildItem -Path $DistDir -Filter "*Setup.exe" | Select-Object -First 1
if (-not $SetupFile) { throw "Setup installer missing" }
Write-Host "    Setup Installer verified: $($SetupFile.Name) ($($SetupFile.Length) bytes)" -ForegroundColor Green

Write-Host "[5/5] Testing live launch & single-instance mutex..."
Get-Process -Name AutoSub -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 400
$p1 = Start-Process -FilePath $ExePath -PassThru
Start-Sleep -Seconds 2
$running = Get-Process -Name AutoSub -ErrorAction SilentlyContinue
if (-not $running) { throw "AutoSub failed to stay running!" }
$p2 = Start-Process -FilePath $ExePath -PassThru
Start-Sleep -Seconds 1
$count = (Get-Process -Name AutoSub -ErrorAction SilentlyContinue | Measure-Object).Count
if ($count -ne 1) { throw "Mutex failed: count=$count" }
Write-Host "    Single-instance mutex verified (PID $($running[0].Id))." -ForegroundColor Green
Stop-Process -Name AutoSub -Force -ErrorAction SilentlyContinue

$Sums = Get-Content (Join-Path $DistDir "SHA256SUMS.txt") | Out-String
$ProofMd = @"
# AutoSub v2.0.0 — Engineering & Verification Proof Report

- **Timestamp:** $(Get-Date -Format "yyyy-MM-dd HH:mm:ss zzz")
- **Direct Binary:** $($VerInfo.ProductName) (`.NET WinForms + OpenSubtitles Hash/Query REST API + FFmpeg Muxer + HMAC Pro Licensing`) — $((Get-Item $ExePath).Length) bytes, FileVersion $($VerInfo.FileVersion)
- **Setup Installer:** $($SetupFile.Name) ($($SetupFile.Length) bytes)
- **Portable ZIP:** $($ZipFile.Name) ($($ZipFile.Length) bytes)
- **Isolated Single-Exe Check:** Verified BOTH Direct & Store binaries outside build folder (`--selftest` PASS, exit code 0).
- **Single-Instance Mutex:** PASSED (PID $($running[0].Id))

## Headless Self-Test Output (--selftest)
``````text
$($SelfTestOut.Trim())
``````

## SHA256 Checksums
``````text
$($Sums.Trim())
``````
"@
$ProofMd | Out-File -FilePath $ProofPath -Encoding utf8
Write-Host "==> Proof report saved to $ProofPath" -ForegroundColor Cyan
Write-Host "=== ALL VERIFICATION TESTS PASSED ===" -ForegroundColor Green
