@echo off
chcp 65001 >nul
setlocal

echo ==================================================
echo   CAI DAT NARA WALLPAPER (WINDOWS)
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

set "TARGET_DIR=%LOCALAPPDATA%\Nara_Wallpaper"
set "OLD_DIR=%LOCALAPPDATA%\KMO_LiveWallpaper"
set "EXE_SRC=%~dp0publish\Nara_Wallpaper.exe"

if not exist "%EXE_SRC%" (
    set "EXE_SRC=%~dp0Nara_Wallpaper.exe"
)

if not exist "%EXE_SRC%" (
    echo [INFO] Chua co file exe, dang tu dong bien dich ung dung...
    call "%~dp0build.bat" --no-pause
    if errorlevel 1 (
        echo.
        echo [LOI] Khong the bien dich Nara Wallpaper. Xem thong bao loi o tren!
        pause
        exit /b 1
    )
    set "EXE_SRC=%~dp0publish\Nara_Wallpaper.exe"
)

if not exist "%EXE_SRC%" (
    echo [LOI] Khong tim thay tep Nara_Wallpaper.exe de cai dat!
    pause
    exit /b 1
)

echo [1/4] Dang don dep phien ban cu (KMO_LiveWallpaper) neu co...
taskkill /F /IM KMO_LiveWallpaper.exe >nul 2>nul
taskkill /F /IM Nara_Wallpaper.exe >nul 2>nul
if exist "%OLD_DIR%" rmdir /S /Q "%OLD_DIR%" >nul 2>nul
del /F /Q "%USERPROFILE%\Desktop\KMO Live Wallpaper.lnk" >nul 2>nul
del /F /Q "%APPDATA%\Microsoft\Windows\Start Menu\Programs\KMO Live Wallpaper.lnk" >nul 2>nul
del /F /Q "%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\KMO Live Wallpaper.lnk" >nul 2>nul
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "KMO_LiveWallpaper" /f >nul 2>nul

echo [2/4] Dang cai dat vao: %TARGET_DIR% ...
if not exist "%TARGET_DIR%" mkdir "%TARGET_DIR%"
copy /Y "%EXE_SRC%" "%TARGET_DIR%\Nara_Wallpaper.exe" >nul
copy /Y "%EXE_SRC%" "%TARGET_DIR%\Nara_Wallpaper.scr" >nul
if exist "%~dp0app.ico" copy /Y "%~dp0app.ico" "%TARGET_DIR%\app.ico" >nul
if exist "%~dp0app.png" copy /Y "%~dp0app.png" "%TARGET_DIR%\app.png" >nul
if exist "%~dp0default_light.mp4" copy /Y "%~dp0default_light.mp4" "%TARGET_DIR%\default_light.mp4" >nul
if exist "%~dp0default_dark.mp4" copy /Y "%~dp0default_dark.mp4" "%TARGET_DIR%\default_dark.mp4" >nul
if exist "%~dp0publish\default_light.mp4" copy /Y "%~dp0publish\default_light.mp4" "%TARGET_DIR%\default_light.mp4" >nul
if exist "%~dp0publish\default_dark.mp4" copy /Y "%~dp0publish\default_dark.mp4" "%TARGET_DIR%\default_dark.mp4" >nul

echo [3/4] Dang tao bieu tuong loi tat Nara Wallpaper ngoai Desktop va Start Menu...
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ws = New-Object -ComObject WScript.Shell; $d = [System.IO.Path]::Combine([Environment]::GetFolderPath('Desktop'), 'Nara Wallpaper.lnk'); $s = $ws.CreateShortcut($d); $s.TargetPath = Join-Path $env:LOCALAPPDATA 'Nara_Wallpaper\Nara_Wallpaper.exe'; $s.WorkingDirectory = Join-Path $env:LOCALAPPDATA 'Nara_Wallpaper'; $s.IconLocation = (Join-Path $env:LOCALAPPDATA 'Nara_Wallpaper\Nara_Wallpaper.exe') + ',0'; $s.Description = 'Nara Wallpaper'; $s.Save(); $sm = [System.IO.Path]::Combine([Environment]::GetFolderPath('Programs'), 'Nara Wallpaper.lnk'); $s2 = $ws.CreateShortcut($sm); $s2.TargetPath = Join-Path $env:LOCALAPPDATA 'Nara_Wallpaper\Nara_Wallpaper.exe'; $s2.WorkingDirectory = Join-Path $env:LOCALAPPDATA 'Nara_Wallpaper'; $s2.IconLocation = (Join-Path $env:LOCALAPPDATA 'Nara_Wallpaper\Nara_Wallpaper.exe') + ',0'; $s2.Description = 'Nara Wallpaper'; $s2.Save()"

echo [4/4] Dang khoi chay Nara Wallpaper...
start "" "%TARGET_DIR%\Nara_Wallpaper.exe"

echo ==================================================
echo   CAI DAT HOAN TAT! NARA WALLPAPER DA KHOI CHAY.
echo ==================================================
timeout /t 3 >nul 2>nul || ping 127.0.0.1 -n 4 >nul
