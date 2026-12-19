@echo off
chcp 65001 >nul
if not exist "%~dp0windows\CaiDat.bat" (
    echo [LOI] Khong tim thay thu muc "windows\CaiDat.bat".
    echo Vui long GIAI NEN file .zip ra thu muc truoc khi chay CaiDat.bat!
    pause
    exit /b 1
)
call "%~dp0windows\CaiDat.bat" %*
