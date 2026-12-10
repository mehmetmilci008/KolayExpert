@echo off
chcp 65001 >nul
REM GitHub'daki son surumu indirir ve derler. SolidWorks KAPALI olmali.
cd /d "%~dp0"
tasklist /FI "IMAGENAME eq SLDWORKS.exe" | find /I "SLDWORKS.exe" >nul
if %errorlevel%==0 ( echo [UYARI] Once SolidWorks'u kapatin. & pause & exit /b 1 )
git pull
if %errorlevel% neq 0 ( echo [HATA] git pull basarisiz. Git kurulu mu? & pause & exit /b 1 )
call derle.bat
echo.
echo Guncellendi. Ilk kez kuruyorsaniz bin\Release\kur.bat dosyasini YONETICI olarak calistirin.
pause
