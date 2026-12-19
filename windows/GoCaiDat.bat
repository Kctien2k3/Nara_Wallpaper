@echo off
chcp 65001 >nul
setlocal

echo ==================================================
echo   GO CAI DAT NARA WALLPAPER (WINDOWS)
echo ==================================================

echo [1/4] Dang dung tien trinh...
taskkill /F /IM Nara_Wallpaper.exe >nul 2>nul
taskkill /F /IM KMO_LiveWallpaper.exe >nul 2>nul

echo [2/4] Dang xoa dang ky tu khoi dong (Registry Run)...
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "Nara_Wallpaper" /f >nul 2>nul
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v "KMO_LiveWallpaper" /f >nul 2>nul

echo [3/4] Dang xoa bieu tuong loi tat (Desktop, Start Menu, Startup)...
powershell -NoProfile -ExecutionPolicy Bypass -Command "foreach ($n in @('Nara Wallpaper.lnk','KMO Live Wallpaper.lnk')) { Remove-Item -Path (Join-Path ([Environment]::GetFolderPath('Desktop')) $n) -Force -ErrorAction SilentlyContinue; Remove-Item -Path (Join-Path ([Environment]::GetFolderPath('Programs')) $n) -Force -ErrorAction SilentlyContinue; Remove-Item -Path (Join-Path ([Environment]::GetFolderPath('Startup')) $n) -Force -ErrorAction SilentlyContinue }"

echo [4/4] Dang xoa du lieu va tep ung dung...
powershell -NoProfile -ExecutionPolicy Bypass -Command "Remove-Item -Path (Join-Path $env:LOCALAPPDATA 'Nara_Wallpaper') -Recurse -Force -ErrorAction SilentlyContinue; Remove-Item -Path (Join-Path $env:LOCALAPPDATA 'KMO_LiveWallpaper') -Recurse -Force -ErrorAction SilentlyContinue; Remove-Item -Path (Join-Path $env:APPDATA 'KMO_LiveWallpaper') -Recurse -Force -ErrorAction SilentlyContinue"

echo ==================================================
echo   GO CAI DAT HOAN TAT! HE THONG DA DUOC DON SACH.
echo ==================================================
ping 127.0.0.1 -n 3 >nul
