@echo off
chcp 65001 >nul
setlocal

if exist "%USERPROFILE%\tools\dotnet\dotnet.exe" (
    set "PATH=%USERPROFILE%\tools\dotnet;%PATH%"
    set "DOTNET_ROOT=%USERPROFILE%\tools\dotnet"
) else if exist "%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe" (
    set "PATH=%LOCALAPPDATA%\Microsoft\dotnet;%PATH%"
    set "DOTNET_ROOT=%LOCALAPPDATA%\Microsoft\dotnet"
)

echo ==================================================
echo   CÀI ĐẶT NARA WALLPAPER (WINDOWS)
echo ==================================================

set "TARGET_DIR=%LOCALAPPDATA%\Nara_Wallpaper"
set "OLD_DIR=%LOCALAPPDATA%\KMO_LiveWallpaper"
set "EXE_SRC=%~dp0publish\Nara_Wallpaper.exe"

if not exist "%EXE_SRC%" (
    set "EXE_SRC=%~dp0Nara_Wallpaper.exe"
)

if not exist "%EXE_SRC%" (
    echo [⚙️] Đang tự động biên dịch ứng dụng...
    call "%~dp0build.bat" --no-pause
    set "EXE_SRC=%~dp0publish\Nara_Wallpaper.exe"
)

if not exist "%EXE_SRC%" (
    echo [❌] Không tìm thấy tệp Nara_Wallpaper.exe để cài đặt!
    ping 127.0.0.1 -n 4 >nul
    exit /b 1
)

echo [🧹] Đang dọn dẹp phiên bản cũ (KMO_LiveWallpaper) nếu có...
taskkill /F /IM KMO_LiveWallpaper.exe >nul 2>nul
taskkill /F /IM Nara_Wallpaper.exe >nul 2>nul
if exist "%OLD_DIR%" rmdir /S /Q "%OLD_DIR%" >nul 2>nul
del /F /Q "%USERPROFILE%\Desktop\KMO Live Wallpaper.lnk" >nul 2>nul
del /F /Q "%APPDATA%\Microsoft\Windows\Start Menu\Programs\KMO Live Wallpaper.lnk" >nul 2>nul
del /F /Q "%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\KMO Live Wallpaper.lnk" >nul 2>nul
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "KMO_LiveWallpaper" /f >nul 2>nul

echo [📦] Đang cài đặt vào: %TARGET_DIR% ...
if not exist "%TARGET_DIR%" mkdir "%TARGET_DIR%"
copy /Y "%EXE_SRC%" "%TARGET_DIR%\Nara_Wallpaper.exe" >nul
copy /Y "%EXE_SRC%" "%TARGET_DIR%\Nara_Wallpaper.scr" >nul
if exist "%~dp0app.ico" copy /Y "%~dp0app.ico" "%TARGET_DIR%\app.ico" >nul
if exist "%~dp0app.png" copy /Y "%~dp0app.png" "%TARGET_DIR%\app.png" >nul
if exist "%~dp0default_light.mp4" copy /Y "%~dp0default_light.mp4" "%TARGET_DIR%\default_light.mp4" >nul
if exist "%~dp0default_dark.mp4" copy /Y "%~dp0default_dark.mp4" "%TARGET_DIR%\default_dark.mp4" >nul
if exist "%~dp0publish\default_light.mp4" copy /Y "%~dp0publish\default_light.mp4" "%TARGET_DIR%\default_light.mp4" >nul
if exist "%~dp0publish\default_dark.mp4" copy /Y "%~dp0publish\default_dark.mp4" "%TARGET_DIR%\default_dark.mp4" >nul

echo [🔗] Đang tạo biểu tượng lối tắt Nara Wallpaper ngoài Desktop và Start Menu...
powershell -NoProfile -Command "$ws = New-Object -ComObject WScript.Shell; $d = [System.IO.Path]::Combine([Environment]::GetFolderPath('Desktop'), 'Nara Wallpaper.lnk'); $s = $ws.CreateShortcut($d); $s.TargetPath = '%TARGET_DIR%\Nara_Wallpaper.exe'; $s.WorkingDirectory = '%TARGET_DIR%'; $s.IconLocation = '%TARGET_DIR%\Nara_Wallpaper.exe,0'; $s.Description = 'Nara Wallpaper'; $s.Save(); $sm = [System.IO.Path]::Combine([Environment]::GetFolderPath('Programs'), 'Nara Wallpaper.lnk'); $s2 = $ws.CreateShortcut($sm); $s2.TargetPath = '%TARGET_DIR%\Nara_Wallpaper.exe'; $s2.WorkingDirectory = '%TARGET_DIR%'; $s2.IconLocation = '%TARGET_DIR%\Nara_Wallpaper.exe,0'; $s2.Description = 'Nara Wallpaper'; $s2.Save()"

echo [🚀] Đang khởi chạy Nara Wallpaper...
start "" "%TARGET_DIR%\Nara_Wallpaper.exe"

echo ==================================================
echo   ✅ CÀI ĐẶT HOÀN TẤT! NARA WALLPAPER ĐÃ KHỞI CHẠY.
echo ==================================================
timeout /t 3 >nul 2>nul || ping 127.0.0.1 -n 4 >nul
