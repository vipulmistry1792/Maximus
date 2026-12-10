<#
.SYNOPSIS
    Automated All-in-One Deployment Script for CCS720 under D:\Software\velox\
.DESCRIPTION
    Creates the D:\Software\velox folder structure, publishes ConfigUI and Worker,
    builds the WinCC .NET 4.8 Control, copies DevExpress libraries, registers COM,
    and configures the CCS_REPORTING_INI environment variable.
#>

param(
    [string]$SourceWorkspace = "$PSScriptRoot\..",
    [string]$TargetRoot = "D:\Software\velox",
    [string]$SqlServer = ".\WINCC",
    [string]$Database = "CCS_720"
)

$ErrorActionPreference = "Stop"

Write-Host "==========================================================" -ForegroundColor Yellow
Write-Host "    CCS720 All-in-One Deployment to $TargetRoot           " -ForegroundColor Yellow
Write-Host "==========================================================" -ForegroundColor Yellow

# 1. Resolve source workspace
$SourceWorkspace = (Resolve-Path $SourceWorkspace).Path
Write-Host "[1/6] Source Workspace: $SourceWorkspace" -ForegroundColor Cyan

# 2. Create directory structure
Write-Host "[2/6] Creating folder structure under $TargetRoot..." -ForegroundColor Cyan
$folders = @("ConfigUI", "Worker", "WinCCControl", "Config", "Logs", "Csv", "Data")
foreach ($f in $folders) {
    $p = Join-Path $TargetRoot $f
    if (-not (Test-Path $p)) {
        New-Item -ItemType Directory -Path $p -Force | Out-Null
        Write-Host "  Created: $p" -ForegroundColor Green
    }
}

# 3. Publish ConfigUI
Write-Host "[3/6] Publishing ConfigUI to $TargetRoot\ConfigUI..." -ForegroundColor Cyan
dotnet publish "$SourceWorkspace\src\Maximus.ConfigUI\Maximus.ConfigUI.csproj" -c Release -o "$TargetRoot\ConfigUI"

# 4. Publish Worker Service
Write-Host "[4/6] Publishing Worker Service to $TargetRoot\Worker..." -ForegroundColor Cyan
dotnet publish "$SourceWorkspace\src\Maximus.Worker\Maximus.Worker.csproj" -c Release -o "$TargetRoot\Worker"

# 5. Build WinCC Control and Deploy
Write-Host "[5/6] Building WinCC Control (.NET 4.8)..." -ForegroundColor Cyan
$msbuild = "C:\Program Files\Microsoft Visual Studio\18\Professional\MSBuild\Current\Bin\MSBuild.exe"
if (-not (Test-Path $msbuild)) {
    $msbuild = & "C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe" -latest -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe | Select-Object -First 1
}

& $msbuild "$SourceWorkspace\src\Maximus.Reporting.WinCC\Maximus.Reporting.WinCC.csproj" /p:Configuration=Release

Write-Host "  Copying Control and DevExpress runtime DLLs..." -ForegroundColor Cyan
Copy-Item "$SourceWorkspace\src\Maximus.Reporting.WinCC\bin\Release\*" -Destination "$TargetRoot\WinCCControl\" -Recurse -Force

# Copy sample INI if not present
$iniFile = "$TargetRoot\Config\Maximus.Reporting.WinCC.ini"
if (-not (Test-Path $iniFile)) {
    Copy-Item "$SourceWorkspace\src\Maximus.Reporting.WinCC\Maximus.Reporting.WinCC.ini.sample" -Destination $iniFile -Force
    Write-Host "  Copied default INI to $iniFile" -ForegroundColor Green
}
Copy-Item $iniFile -Destination "$TargetRoot\WinCCControl\Maximus.Reporting.WinCC.ini" -Force

# 6. Register COM Interop
Write-Host "[6/6] Registering COM Interop via RegAsm..." -ForegroundColor Cyan
$regasm = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\RegAsm.exe"
if (Test-Path $regasm) {
    & $regasm "$TargetRoot\WinCCControl\Maximus.Reporting.WinCC.dll" /codebase /tlb
    Write-Host "  COM Registration Succeeded!" -ForegroundColor Green
} else {
    Write-Warning "RegAsm.exe not found at $regasm. Please register manually."
}

# 7. Environment Variable
[Environment]::SetEnvironmentVariable("CCS_REPORTING_INI", "$TargetRoot\Config\Maximus.Reporting.WinCC.ini", "Machine")
Write-Host "Set CCS_REPORTING_INI to $TargetRoot\Config\Maximus.Reporting.WinCC.ini" -ForegroundColor Green

Write-Host ""
Write-Host "==========================================================" -ForegroundColor Green
Write-Host "    Deployment to $TargetRoot Completed!                 " -ForegroundColor Green
Write-Host "==========================================================" -ForegroundColor Green
Write-Host "Next steps:"
Write-Host " 1. Verify appsettings in $TargetRoot\Worker and $TargetRoot\ConfigUI"
Write-Host " 2. Install Windows Service:"
Write-Host "    sc.exe create `"Maximus.DataService`" binPath= `"`"$TargetRoot\Worker\Maximus.Worker.exe`"`" start= auto"
Write-Host "    sc.exe start `"Maximus.DataService`""
Write-Host " 3. Insert CcsReportControl into WinCC Graphics Designer (.pdl)"
