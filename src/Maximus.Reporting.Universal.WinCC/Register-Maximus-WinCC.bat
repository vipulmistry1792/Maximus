@echo off
setlocal
set DLL=%~dp0Maximus.Reporting.Universal.WinCC.dll
if not exist "%DLL%" (
    echo [ERROR] %DLL% not found. Build Maximus.Reporting.Universal.WinCC first.
    exit /b 1
)
set REGASM_64=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe
set REGASM_32=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\RegAsm.exe
if exist "%REGASM_64%" (
    "%REGASM_64%" "%DLL%" /codebase /tlb
) else (
    "%REGASM_32%" "%DLL%" /codebase /tlb
)
endlocal
