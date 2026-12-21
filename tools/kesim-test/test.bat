@echo off
chcp 65001 >nul
cd /d "%~dp0"
dotnet build KesimTest.csproj -c Release -nologo -v q
if %errorlevel% neq 0 ( echo [HATA] Test derlemesi basarisiz. & pause & exit /b 1 )
bin\Release\net48\KesimTest.exe
pause
