# check-icu-deps.ps1
# Analyzes dependencies of ICU DLLs in the build output or installed MSIX package.
# Usage: .\check-icu-deps.ps1 [-Path <directory-containing-icuuc77.dll>]

param(
    [string]$Path = "."
)

$ErrorActionPreference = "Continue"

Write-Host "=== ICU Dependency Checker ===" -ForegroundColor Cyan
Write-Host "Timestamp: $(Get-Date -Format 'o')"
Write-Host ""

# Find icuuc77.dll
$icuDlls = @("icuuc77.dll", "icudt77.dll")
foreach ($dll in $icuDlls) {
    $dllPath = Join-Path $Path $dll
    if (Test-Path $dllPath) {
        Write-Host "Found: $dllPath" -ForegroundColor Green
        $fi = Get-Item $dllPath
        Write-Host "  Size: $($fi.Length) bytes"
        Write-Host "  Modified: $($fi.LastWriteTimeUtc.ToString('o'))"

        # Try dumpbin if available (requires VS Developer Command Prompt)
        $dumpbin = Get-Command "dumpbin.exe" -ErrorAction SilentlyContinue
        if ($dumpbin) {
            Write-Host "  Dependencies (dumpbin /dependents):" -ForegroundColor Yellow
            & dumpbin.exe /dependents $dllPath | Where-Object { $_ -match "\.dll" } | ForEach-Object {
                Write-Host "    $_"
            }
        }
        else {
            Write-Host "  (dumpbin not available - install Visual Studio for dependency analysis)" -ForegroundColor DarkYellow
        }

        # Check digital signature
        try {
            $sig = Get-AuthenticodeSignature $dllPath
            Write-Host "  Signature: $($sig.Status) ($($sig.SignerCertificate.Subject))"
        }
        catch {
            Write-Host "  Signature: Could not check"
        }

        # Check PE architecture
        try {
            $bytes = [System.IO.File]::ReadAllBytes($dllPath)
            $peOffset = [BitConverter]::ToInt32($bytes, 0x3C)
            $machine = [BitConverter]::ToUInt16($bytes, $peOffset + 4)
            $archStr = switch ($machine) {
                0x014c { "x86 (32-bit)" }
                0x8664 { "x64 (64-bit)" }
                0xAA64 { "ARM64" }
                default { "Unknown (0x{0:X4})" -f $machine }
            }
            Write-Host "  PE Architecture: $archStr" -ForegroundColor Cyan
        }
        catch {
            Write-Host "  PE Architecture: Could not determine"
        }

        Write-Host ""
    }
    else {
        Write-Host "NOT FOUND: $dllPath" -ForegroundColor Red
    }
}

# Check CRT availability
Write-Host "--- CRT Runtime Check ---" -ForegroundColor Cyan
$crtDlls = @("vcruntime140.dll", "vcruntime140_1.dll", "ucrtbase.dll", "msvcp140.dll")
$system32 = [System.Environment]::GetFolderPath([System.Environment+SpecialFolder]::System)

foreach ($crt in $crtDlls) {
    $sysPath = Join-Path $system32 $crt
    $appPath = Join-Path $Path $crt
    $inSys = Test-Path $sysPath
    $inApp = Test-Path $appPath
    Write-Host "  $crt : System32=$(if($inSys){'YES'}else{'NO'})  AppDir=$(if($inApp){'YES'}else{'NO'})"
}

# Check for MSIX package context
Write-Host ""
Write-Host "--- MSIX Package Context ---" -ForegroundColor Cyan
$packagePath = $env:PACKAGE_PATH
if ($packagePath) {
    Write-Host "  Running in MSIX context: $packagePath"
}
else {
    Write-Host "  Not running in MSIX context (PACKAGE_PATH not set)"
}

# Check WindowsApps folder for installed packages
$windowsApps = "C:\Program Files\WindowsApps"
if (Test-Path $windowsApps -ErrorAction SilentlyContinue) {
    $matchingPackages = Get-ChildItem $windowsApps -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -like "*icucrashrepro*" -or $_.Name -like "*chorus*" }
    if ($matchingPackages) {
        Write-Host "  Found installed packages:"
        foreach ($pkg in $matchingPackages) {
            Write-Host "    $($pkg.FullName)"
            $icuInPkg = Get-ChildItem $pkg.FullName -Filter "icuuc77.dll" -Recurse -ErrorAction SilentlyContinue
            if ($icuInPkg) {
                foreach ($f in $icuInPkg) {
                    Write-Host "      icuuc77.dll at: $($f.FullName) ($($f.Length) bytes)"
                }
            }
            else {
                Write-Host "      icuuc77.dll: NOT FOUND in package" -ForegroundColor Red
            }
        }
    }
    else {
        Write-Host "  No matching packages found in WindowsApps"
    }
}

Write-Host ""
Write-Host "=== Done ===" -ForegroundColor Cyan
