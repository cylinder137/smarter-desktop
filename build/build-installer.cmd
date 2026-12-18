@echo off
setlocal

set "ROOT=%~dp0.."
set "ISCC=%LOCALAPPDATA%\Programs\Inno Setup 6\ISCC.exe"

call "%~dp0publish-single-file.cmd"
if errorlevel 1 exit /b 1

if not exist "%ISCC%" (
    echo ERROR: Inno Setup compiler not found: "%ISCC%" 1>&2
    exit /b 1
)

"%ISCC%" "%ROOT%\installer\SmartDesktop.iss"
if errorlevel 1 exit /b 1

if not exist "%ROOT%\artifacts\installer\SmartDesktop-Setup-0.1.0-win-x64.exe" (
    echo ERROR: Installer was not produced. 1>&2
    exit /b 1
)

echo Installer: %ROOT%\artifacts\installer\SmartDesktop-Setup-0.1.0-win-x64.exe
exit /b 0
