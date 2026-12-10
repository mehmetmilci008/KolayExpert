@echo off
chcp 65001 >nul
REM KolayExpert kurulum - YONETICI OLARAK CALISTIRIN (sag tik > Yonetici olarak calistir)
cd /d "%~dp0"
net session >nul 2>&1
if %errorlevel% neq 0 (
  echo [HATA] Bu dosyayi YONETICI olarak calistirin.
  pause & exit /b 1
)
if not exist "KolayExpert.dll" (
  echo [HATA] KolayExpert.dll bu klasorde bulunamadi. Once projeyi derleyin ^(derle.bat^).
  pause & exit /b 1
)
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe" /codebase "%~dp0KolayExpert.dll"
if %errorlevel% neq 0 ( echo [HATA] Kayit basarisiz. & pause & exit /b 1 )
echo.
echo KolayExpert kaydedildi. SolidWorks'u yeniden baslatin.
echo Araclar ^> Eklentiler menusunde "KolayExpert" isaretli olmali.
pause
