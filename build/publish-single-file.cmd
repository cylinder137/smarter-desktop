@echo off
setlocal

set "ROOT=%~dp0.."
pushd "%ROOT%" || exit /b 1

rem DESIGN.md 8.7: self-contained, compressed single-file win-x64 publish.
rem --output only selects the artifact location; it does not change publish semantics.
dotnet publish src/SmartDesktop.App -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
  -p:EnableCompressionInSingleFile=true -p:DebugType=None ^
  --output "artifacts\publish\win-x64"
set "PUBLISH_EXIT=%ERRORLEVEL%"

popd
if not "%PUBLISH_EXIT%"=="0" exit /b %PUBLISH_EXIT%

if not exist "%ROOT%\artifacts\publish\win-x64\SmartDesktop.App.exe" (
    echo ERROR: SmartDesktop.App.exe was not produced. 1>&2
    exit /b 1
)

echo Published: %ROOT%\artifacts\publish\win-x64\SmartDesktop.App.exe
exit /b 0
