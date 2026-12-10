@echo off
chcp 65001 >nul
REM Visual Studio 2019/2022 veya Build Tools gerekir (.NET Framework 4.8 Developer Pack ile).
REM SolidWorks farkli bir klasore kuruluysa asagidaki yolu degistirin.
cd /d "%~dp0"
set SWDIR=C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS
dotnet build KolayExpert.csproj -c Release -p:SolidWorksDir="%SWDIR%"
if %errorlevel% neq 0 ( echo [HATA] Derleme basarisiz. & pause & exit /b 1 )
echo.
echo Derleme tamam: bin\Release\KolayExpert.dll
echo Simdi bin\Release\kur.bat dosyasini YONETICI olarak calistirin.
pause
