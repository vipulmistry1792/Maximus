@echo off
REM ============================================================================
REM  Register-WinCC-Control.bat
REM
REM  Registers Maximus.Auth.WinCC.dll for COM interop so Siemens WinCC Explorer's
REM  Graphics Designer picks it up under Insert -> Object -> .NET Controls.
REM
REM  Run as Administrator, from the folder containing the built DLL
REM  (typically bin\Release\Maximus.Auth.WinCC.dll or bin\Debug\Maximus.Auth.WinCC.dll).
REM ============================================================================

setlocal

set DLL=%~dp0Maximus.Auth.WinCC.dll
if not exist "%DLL%" (
    echo [ERROR] %DLL% not found. Run this from the folder containing the built DLL.
    goto :end
)

set REGASM_64=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe
set REGASM_32=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\RegAsm.exe

echo Registering %DLL% for WinCC COM Interop ...
if exist "%REGASM_64%" (
    "%REGASM_64%" "%DLL%" /codebase /tlb
)
if exist "%REGASM_32%" (
    "%REGASM_32%" "%DLL%" /codebase /tlb
)

if errorlevel 1 (
    echo [ERROR] Registration failed. Are you running as Administrator?
) else (
    echo [OK] CcsAuthControl is now registered and available in WinCC Graphics Designer
    echo      under: Insert -^> Object -^> .NET Controls -^> CcsAuthControl
    echo      ProgID: CCS.Auth.WinCC.CcsAuthControl
)

:end
endlocal
pause

