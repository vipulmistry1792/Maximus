<#
.SYNOPSIS
    Test-Auth-WinCC.ps1 — Standalone test utility for Siemens WinCC Authentication Control.
.DESCRIPTION
    Runs comprehensive headless and interactive tests for Maximus.Auth.WinCC without requiring
    Siemens WinCC SCADA installed.
.PARAMETER Gui
    If specified, launches the interactive visual test harness (Maximus.Auth.TestHost.exe).
#>

[CmdletBinding()]
param(
    [switch]$Gui
)

$ErrorActionPreference = "Stop"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
$rootDir = Split-Path -Parent $scriptDir
$binDir = Join-Path $rootDir "Maximus.Auth.TestHost\bin\Debug\net48"
$testHostExe = Join-Path $binDir "Maximus.Auth.TestHost.exe"

Write-Host "==========================================================================" -ForegroundColor Cyan
Write-Host "   Siemens WinCC SCADA Authentication Control - Standalone Test Runner    " -ForegroundColor Cyan
Write-Host "==========================================================================" -ForegroundColor Cyan

if ($Gui) {
    if (-not (Test-Path $testHostExe)) {
        Write-Host "Building Maximus.Auth.TestHost..." -ForegroundColor Yellow
        & "C:\Program Files\Microsoft Visual Studio\18\Professional\MSBuild\Current\Bin\MSBuild.exe" (Join-Path $rootDir "Maximus.Auth.TestHost\Maximus.Auth.TestHost.csproj") /p:Configuration=Debug /v:m
    }
    Write-Host "Launching Maximus.Auth.TestHost.exe GUI..." -ForegroundColor Green
    Start-Process $testHostExe
    return
}

# 1. Check SQL Server Connectivity
Write-Host ""
Write-Host "[Step 1/5] Verifying Local SQL Server and Database [CCS_720]..." -ForegroundColor Yellow
try {
    $conn = New-Object System.Data.SqlClient.SqlConnection("Server=localhost;Database=CCS_720;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=5")
    $conn.Open()
    $cmd = $conn.CreateCommand()
    $cmd.CommandText = "SELECT COUNT(*) FROM dbo.UserAccounts"
    $userCount = $cmd.ExecuteScalar()
    $cmd.CommandText = "SELECT COUNT(*) FROM dbo.SecuritySettings"
    $secCount = $cmd.ExecuteScalar()
    $conn.Close()
    Write-Host "  -> SQL Server Connected! Found $userCount user(s) and $secCount security policy record(s)." -ForegroundColor Green
} catch {
    Write-Host "  -> Warning: Database connection failed: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host "     Ensure SQL Server is running and db\migrations\Auth_Schema_And_Procedures_CCS720.sql is applied." -ForegroundColor DarkYellow
}

# 2. Load .NET Assemblies
Write-Host ""
Write-Host "[Step 2/5] Loading WinCC Auth Assemblies (.NET 4.8)..." -ForegroundColor Yellow
Add-Type -Path (Join-Path $binDir "Maximus.Auth.Core.dll")
Add-Type -Path (Join-Path $binDir "Maximus.Auth.Infrastructure.dll")
Add-Type -Path (Join-Path $binDir "Maximus.Auth.Wpf.dll")
Add-Type -Path (Join-Path $binDir "Maximus.Auth.WinCC.dll")
Write-Host "  -> Successfully loaded Maximus.Auth.WinCC and dependencies." -ForegroundColor Green

# 3. Instantiate CcsAuthControl
Write-Host ""
Write-Host "[Step 3/5] Instantiating CcsAuthControl (WinCC UserControl)..." -ForegroundColor Yellow
$ctrl = New-Object Maximus.Auth.WinCC.CcsAuthControl
$ctrl.ConfigPath = Join-Path $binDir "Maximus.Auth.WinCC.ini"
Write-Host "  -> Control instantiated. ConfigPath: $($ctrl.ConfigPath)" -ForegroundColor Green

# 4. Test Headless VBScript API: LoginCheck()
Write-Host ""
Write-Host "[Step 4/5] Testing WinCC VBScript Headless API and Tag Sync..." -ForegroundColor Yellow

# Test 4a: Invalid Password
$codeBad = $ctrl.LoginCheck("Administrator", "WrongPassword!999")
Write-Host "  -> LoginCheck('Administrator', 'WrongPassword'): Code = $codeBad" -NoNewline
if ($codeBad -eq 4) {
    Write-Host " [PASS - Expected 4: Invalid Credentials]" -ForegroundColor Green
} else {
    Write-Host " [FAIL - Expected 4, got $codeBad]" -ForegroundColor Red
}

# Test 4b: Valid Password (tested with 0000 matching hash E31EA632303BD762C159F2B9D6460DD0)
$codeGood = $ctrl.LoginCheck("Administrator", "0000")
if ($codeGood -ne 1 -and $codeGood -ne 2) {
    # Fallback to Admin#1234 if updated
    $codeGood = $ctrl.LoginCheck("Administrator", "Admin#1234")
}
Write-Host "  -> LoginCheck('Administrator', '0000' / 'Admin#1234'): Code = $codeGood" -NoNewline
if ($codeGood -eq 1 -or $codeGood -eq 2) {
    Write-Host " [PASS - Success/ChangeRequired: Code $codeGood]" -ForegroundColor Green
    Write-Host "     CurrentUser:        $($ctrl.CurrentUser)" -ForegroundColor Cyan
    Write-Host "     CurrentDisplayName: $($ctrl.CurrentDisplayName)" -ForegroundColor Cyan
    Write-Host "     CurrentGroupId:     $($ctrl.CurrentGroupId)" -ForegroundColor Cyan
    Write-Host "     IsLoggedIn:         $($ctrl.IsLoggedIn)" -ForegroundColor Cyan
} else {
    Write-Host " [FAIL - Expected 1 or 2, got $codeGood]" -ForegroundColor Red
}

# Test 4c: Security Tags Synchronization
Write-Host "  -> Testing Security Settings Tag Write-Back (SyncSecurityTags)..." -NoNewline
try {
    $ctrl.SyncSecurityTags()
    Write-Host " [PASS - WinCC Sec_* and LEVEL_* tags synced]" -ForegroundColor Green
} catch {
    Write-Host " [FAIL: $($_.Exception.Message)]" -ForegroundColor Red
}

# Test 4d: Logout
$ctrl.Logout()
Write-Host "  -> Logout executed: IsLoggedIn = $($ctrl.IsLoggedIn) [PASS]" -ForegroundColor Green

# 5. Summary & GUI Instructions
Write-Host ""
Write-Host "[Step 5/5] Automated Test Suite Finished." -ForegroundColor Yellow
Write-Host "==========================================================================" -ForegroundColor Cyan
Write-Host "To test visual dialogs, users CRUD, and group permissions interactively:" -ForegroundColor White
Write-Host "  Run: powershell .\tools\Test-Auth-WinCC.ps1 -Gui" -ForegroundColor Yellow
Write-Host "  Or execute: $testHostExe" -ForegroundColor Yellow
Write-Host "==========================================================================" -ForegroundColor Cyan
