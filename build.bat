@echo off
setlocal DisableDelayedExpansion
pushd "%~dp0" || exit /b 1

set "miu_copyright=Copyright (c) 2026 Miu Desktop"
echo.
echo Building Miu Desktop for Windows x64
setlocal EnableDelayedExpansion
echo(!miu_copyright!
endlocal
echo GitHub: https://github.com/khanhskyLVT
echo.

where dotnet.exe >nul 2>&1
if errorlevel 1 (
    echo Install the .NET 8 SDK for Windows, then run build.bat again.
    popd
    exit /b 1
)

dotnet publish "MiuDesktop.csproj" -c Release -r win-x64 --self-contained true ^
    --source "https://api.nuget.org/v3/index.json" -p:RestoreConfigFile="%CD%\NuGet.Config" ^
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true ^
    -p:EnableSingleFileAnalyzer=false -p:DebugType=None ^
    -p:Copyright="%miu_copyright%" -o "bin\publish"
set "build_status=%errorlevel%"

if "%build_status%"=="0" (
    echo.
    echo Built "%CD%\bin\publish\Miu.exe"
)

popd
exit /b %build_status%
