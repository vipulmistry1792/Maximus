@echo off
REM ============================================================================
REM  Register-WinCC-Control.bat
REM
REM  Registers Maximus.Reporting.BlenderWinCC.dll for COM interop so WinCC Explorer's
REM  Graphics Designer picks it up under Insert -> Object -> .NET Controls.
REM
REM  Run as Administrator, from the folder containing the built DLL
REM  (typically bin\Release\Maximus.Reporting.BlenderWinCC.dll).
REM
REM  DevExpress 22.2 runtime + System.Data.SqlClient must already be on the
REM  target machine (both are shipped with the Maximus.Reporting.Desktop installer).
REM ============================================================================

setlocal

set DLL=%~dp0Maximus.Reporting.BlenderWinCC.dll
if not exist "%DLL%" (
    echo [ERROR] %DLL% not found. Run this from the folder containing the built DLL.
    goto :end
)

set REGASM_64=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe
set REGASM_32=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\RegAsm.exe

echo Registering %DLL% ...
if exist "%REGASM_64%" (
    "%REGASM_64%" "%DLL%" /codebase /tlb
) else (
    "%REGASM_32%" "%DLL%" /codebase /tlb
)

if errorlevel 1 (
    echo [ERROR] Registration failed. Are you Administrator? Is the DevExpress runtime installed?
) else (
    echo [OK] CcsReportControl is now available in WinCC Graphics Designer under
    echo      Insert -> Object -> .NET Controls.
)

:end
endlocal
pause
