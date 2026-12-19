@echo off
chcp 65001 >nul
setlocal
echo ==================================================
echo   BIEN DICH NARA WALLPAPER CHO WINDOWS (x64)
echo ==================================================

if exist "%USERPROFILE%\tools\dotnet\dotnet.exe" (
    set "PATH=%USERPROFILE%\tools\dotnet;%PATH%"
    set "DOTNET_ROOT=%USERPROFILE%\tools\dotnet"
) else if exist "%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe" (
    set "PATH=%LOCALAPPDATA%\Microsoft\dotnet;%PATH%"
    set "DOTNET_ROOT=%LOCALAPPDATA%\Microsoft\dotnet"
) else if exist "%ProgramFiles%\dotnet\dotnet.exe" (
    set "PATH=%ProgramFiles%\dotnet;%PATH%"
    set "DOTNET_ROOT=%ProgramFiles%\dotnet"
)

where dotnet >nul 2>nul
if %errorlevel% neq 0 (
    echo [THONG BAO] May tinh chua co .NET 8.0 SDK.
    echo [1/3] Dang tu dong tai va cai .NET 8.0 SDK tu Microsoft ^(khong can quyen Admin^)...
    powershell -NoProfile -ExecutionPolicy Bypass -Command "[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; $dir = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet'; New-Item -ItemType Directory -Force -Path $dir | Out-Null; $s = Join-Path $env:TEMP 'dotnet-install.ps1'; Invoke-WebRequest -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $s -UseBasicParsing; & $s -Channel 8.0 -InstallDir $dir"
    if exist "%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe" (
        set "PATH=%LOCALAPPDATA%\Microsoft\dotnet;%PATH%"
        set "DOTNET_ROOT=%LOCALAPPDATA%\Microsoft\dotnet"
    )
)

where dotnet >nul 2>nul
if %errorlevel% neq 0 (
    echo [LOI] Khong the cai dat .NET 8.0 SDK tu dong.
    echo Vui long tai thu cong tai: https://dotnet.microsoft.com/download/dotnet/8.0
    if "%~1" neq "--no-pause" pause
    exit /b 1
)

echo [2/3] Dang bien dich nhanh Nara_Wallpaper.exe ^(che do nhe, khong tai 300MB runtime^)...
echo       Vui long cho khoang 15-45 giay ^(dung dong cua so^)...
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_NOLOGO=1"
dotnet publish "%~dp0KMO_LiveWallpaper.csproj" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -o "%~dp0publish"

if %errorlevel% neq 0 (
    echo.
    echo [LOI] Qua trinh bien dich that bai! Chup lai man hinh loi o tren neu can ho tro.
    if "%~1" neq "--no-pause" pause
    exit /b 1
)

echo [3/3] Dong goi hoan tat tai: %~dp0publish\Nara_Wallpaper.exe
echo ==================================================
echo   THANH CONG! San sang cai dat Nara Wallpaper.
echo ==================================================
if "%~1" neq "--no-pause" pause
