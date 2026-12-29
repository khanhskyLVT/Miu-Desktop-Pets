@echo off
setlocal DisableDelayedExpansion
pushd "%~dp0" || exit /b 1

where dotnet.exe >nul 2>&1
if errorlevel 1 (
    echo Install the .NET 8 SDK for Windows, then run build.bat again.
    popd
    exit /b 1
)

echo Building Miu Desktop for Windows x64
echo Copyright ^(c^) 2026 Miu Desktop
echo https://github.com/khanhskyLVT
dotnet publish "MiuDesktop.csproj" -c Release -r win-x64 --self-contained false ^
    -p:RestoreConfigFile="%CD%\NuGet.Config" -p:PublishSingleFile=true ^
    -p:EnableSingleFileAnalyzer=false -p:DebugType=None -o "bin\publish"
set "build_status=%errorlevel%"

if "%build_status%"=="0" (
    echo.
    echo Built "%CD%\bin\publish\Miu.exe"
    echo Keep the Live2D directory beside Miu.exe.
    if exist "bin\publish\Live2DCubismCore.dll" (
        echo Cubism Core is present. Keep its DLL beside Miu.exe.
    ) else (
        echo Sprite mode is available. See README.md for optional Live2D setup.
    )
)

popd
exit /b %build_status%
