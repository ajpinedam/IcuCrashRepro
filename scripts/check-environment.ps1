# check-environment.ps1
# Collects system environment information relevant to ICU loading issues.
# Usage: .\check-environment.ps1 [-OutputFile <path>]

param(
    [string]$OutputFile = ""
)

$ErrorActionPreference = "Continue"

function Write-Info($label, $value) {
    Write-Host "  ${label}: $value"
    if ($script:sb) { $script:sb.AppendLine("  ${label}: $value") | Out-Null }
}

$script:sb = [System.Text.StringBuilder]::new()

Write-Host "=== Environment Diagnostics ===" -ForegroundColor Cyan
$script:sb.AppendLine("=== Environment Diagnostics ===") | Out-Null
$script:sb.AppendLine("Timestamp: $(Get-Date -Format 'o')") | Out-Null
Write-Host "Timestamp: $(Get-Date -Format 'o')"

Write-Host ""
Write-Host "--- OS Information ---" -ForegroundColor Yellow
$script:sb.AppendLine("`n--- OS Information ---") | Out-Null
$os = Get-CimInstance Win32_OperatingSystem -ErrorAction SilentlyContinue
if ($os) {
    Write-Info "Name" $os.Caption
    Write-Info "Version" $os.Version
    Write-Info "Build" $os.BuildNumber
    Write-Info "Architecture" $os.OSArchitecture
    Write-Info "Locale" $os.Locale
    Write-Info "MUILanguages" ($os.MUILanguages -join ", ")
}
else {
    Write-Info "OS" ([System.Environment]::OSVersion.VersionString)
}

Write-Host ""
Write-Host "--- .NET Runtimes ---" -ForegroundColor Yellow
$script:sb.AppendLine("`n--- .NET Runtimes ---") | Out-Null
$runtimes = & dotnet --list-runtimes 2>$null
if ($runtimes) {
    foreach ($rt in $runtimes) {
        Write-Info "Runtime" $rt
    }
}
else {
    Write-Info "dotnet" "not found or error"
}

Write-Host ""
Write-Host "--- .NET SDKs ---" -ForegroundColor Yellow
$script:sb.AppendLine("`n--- .NET SDKs ---") | Out-Null
$sdks = & dotnet --list-sdks 2>$null
if ($sdks) {
    foreach ($sdk in $sdks) {
        Write-Info "SDK" $sdk
    }
}

Write-Host ""
Write-Host "--- VC++ Redistributables ---" -ForegroundColor Yellow
$script:sb.AppendLine("`n--- VC++ Redistributables ---") | Out-Null
$vcRedists = Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\*" -ErrorAction SilentlyContinue
if ($vcRedists) {
    foreach ($vc in $vcRedists) {
        Write-Info "$($vc.PSChildName)" "v$($vc.Major).$($vc.Minor).$($vc.Bld) (installed: $($vc.Installed))"
    }
}
else {
    # Try alternative registry path
    $vcRedists2 = Get-ItemProperty "HKLM:\SOFTWARE\WOW6432Node\Microsoft\VisualStudio\14.0\VC\Runtimes\*" -ErrorAction SilentlyContinue
    if ($vcRedists2) {
        foreach ($vc in $vcRedists2) {
            Write-Info "$($vc.PSChildName)" "v$($vc.Major).$($vc.Minor).$($vc.Bld)"
        }
    }
    else {
        Write-Info "VC++ Redist" "Not found in registry"
    }
}

Write-Host ""
Write-Host "--- Windows App Runtime ---" -ForegroundColor Yellow
$script:sb.AppendLine("`n--- Windows App Runtime ---") | Out-Null
$warPackages = Get-AppxPackage -Name "Microsoft.WindowsAppRuntime*" -ErrorAction SilentlyContinue
if ($warPackages) {
    foreach ($pkg in $warPackages) {
        Write-Info "$($pkg.Name)" "$($pkg.Version) ($($pkg.Architecture))"
    }
}
else {
    Write-Info "WindowsAppRuntime" "Not found or access denied"
}

Write-Host ""
Write-Host "--- Key System DLLs ---" -ForegroundColor Yellow
$script:sb.AppendLine("`n--- Key System DLLs ---") | Out-Null
$system32 = [System.Environment]::GetFolderPath([System.Environment+SpecialFolder]::System)
$keyDlls = @(
    "vcruntime140.dll", "vcruntime140_1.dll", "ucrtbase.dll",
    "msvcp140.dll", "icu.dll", "icuuc.dll", "icuin.dll", "icudt.dll"
)
foreach ($dll in $keyDlls) {
    $path = Join-Path $system32 $dll
    if (Test-Path $path) {
        $fi = Get-Item $path
        $ver = $fi.VersionInfo.FileVersion
        Write-Info $dll "$ver ($($fi.Length) bytes)"
    }
    else {
        Write-Info $dll "NOT FOUND"
    }
}

Write-Host ""
Write-Host "--- Antivirus ---" -ForegroundColor Yellow
$script:sb.AppendLine("`n--- Antivirus ---") | Out-Null
$av = Get-CimInstance -Namespace "root/SecurityCenter2" -ClassName AntiVirusProduct -ErrorAction SilentlyContinue
if ($av) {
    foreach ($product in $av) {
        Write-Info "AV" "$($product.displayName) (state: $($product.productState))"
    }
}
else {
    Write-Info "AV" "Could not query (may need elevation)"
}

Write-Host ""
Write-Host "--- Process Info ---" -ForegroundColor Yellow
$script:sb.AppendLine("`n--- Process Info ---") | Out-Null
Write-Info "ProcessArchitecture" ([System.Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture)
Write-Info "Is64BitOS" ([System.Environment]::Is64BitOperatingSystem)
Write-Info "Is64BitProcess" ([System.Environment]::Is64BitProcess)
Write-Info "UserName" ([System.Environment]::UserName)
Write-Info "MachineName" ([System.Environment]::MachineName)

Write-Host ""
Write-Host "=== Done ===" -ForegroundColor Cyan
$script:sb.AppendLine("`n=== Done ===") | Out-Null

if ($OutputFile) {
    $script:sb.ToString() | Out-File -FilePath $OutputFile -Encoding utf8
    Write-Host "Output saved to: $OutputFile" -ForegroundColor Green
}
