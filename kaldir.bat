@echo off
chcp 65001 >nul
REM KolayExpert kaldirma - YONETICI OLARAK CALISTIRIN
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe" /unregister "%~dp0KolayExpert.dll"
echo KolayExpert kaydi silindi. SolidWorks'u yeniden baslatin.
pause
