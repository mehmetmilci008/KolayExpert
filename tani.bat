@echo off
chcp 65001 >nul
REM KolayExpert kurulum teshisi - sonuc tani.txt dosyasina yazilir ve acilir.
cd /d "%~dp0"
set GUID={f090114f-387e-4286-95d5-3d26dd4f9e4d}
set OUT=%~dp0tani.txt
set DLL=%~dp0bin\Release\KolayExpert.dll

echo KolayExpert teshis raporu - %date% %time% > "%OUT%"
echo Klasor: %~dp0 >> "%OUT%"
echo. >> "%OUT%"

echo [1] Derlenmis DLL >> "%OUT%"
if exist "%DLL%" (
  for %%F in ("%DLL%") do echo   VAR: %%~fF  boyut=%%~zF  tarih=%%~tF >> "%OUT%"
) else (
  echo   YOK: %DLL%  ^<-- derle.bat basarisiz olmus, derle.bat ciktisini gonderin >> "%OUT%"
)
for %%N in (SolidWorks.Interop.sldworks.dll SolidWorks.Interop.swconst.dll SolidWorks.Interop.swpublished.dll) do (
  if exist "%~dp0bin\Release\%%N" (echo   VAR: %%N >> "%OUT%") else (echo   YOK: %%N >> "%OUT%")
)
if exist "%~dp0bin\Release\Icons\sac_32.png" (echo   VAR: Icons klasoru >> "%OUT%") else (echo   YOK: bin\Release\Icons >> "%OUT%")
echo. >> "%OUT%"

echo [2] COM kaydi - DLL'in kayitli yolu (CodeBase) >> "%OUT%"
reg query "HKCR\CLSID\%GUID%\InprocServer32" /v CodeBase >> "%OUT%" 2>&1
reg query "HKLM\SOFTWARE\Classes\CLSID\%GUID%\InprocServer32" /v CodeBase >> "%OUT%" 2>&1
echo. >> "%OUT%"

echo [3] SolidWorks eklenti kaydi >> "%OUT%"
reg query "HKLM\SOFTWARE\SolidWorks\Addins\%GUID%" >> "%OUT%" 2>&1
reg query "HKCU\Software\SolidWorks\AddInsStartup\%GUID%" >> "%OUT%" 2>&1
echo. >> "%OUT%"

echo [4] .NET Framework surumu (528040 ve uzeri = 4.8) >> "%OUT%"
reg query "HKLM\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" /v Release >> "%OUT%" 2>&1
echo. >> "%OUT%"

echo [5] SolidWorks kurulum klasoru >> "%OUT%"
if exist "C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\api\redist\SolidWorks.Interop.sldworks.dll" (
  echo   VAR: C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS >> "%OUT%"
) else (
  echo   YOK: varsayilan klasorde degil - derle.bat icindeki SWDIR satirini duzeltin >> "%OUT%"
)
echo. >> "%OUT%"

echo [6] Gunluk dosyasi >> "%OUT%"
if exist "%APPDATA%\KolayExpert\kolayexpert.log" (type "%APPDATA%\KolayExpert\kolayexpert.log" >> "%OUT%") else (echo   kolayexpert.log YOK - SolidWorks eklentiyi hic yuklememis >> "%OUT%")

echo. >> "%OUT%"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tani.ps1" >> "%OUT%" 2>&1

start notepad "%OUT%"
