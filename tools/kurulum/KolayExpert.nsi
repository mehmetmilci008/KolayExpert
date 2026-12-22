; KolayExpert kurulum dosyası (NSIS 3, Unicode)
; Derleme:  makensis -DSURUM=2.5.1 -DKAYNAK=<bin\Release yolu> -DCIKTI=<setup.exe yolu> KolayExpert.nsi
; KAYNAK içinde: KolayExpert.dll, SolidWorks.Interop.{sldworks,swconst,swpublished}.dll, Icons\*.png
; MaliyetAyarlar (fiyatlar, tezgah değerleri) pakete KONMAZ; program ilk açılışta örneklerini üretir.
Unicode true
!include MUI2.nsh
!include x64.nsh
!include LogicLib.nsh

!define REGASM "$WINDIR\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe"
!define KALDIR "Software\Microsoft\Windows\CurrentVersion\Uninstall\KolayExpert"

Name "KolayExpert ${SURUM}"
OutFile "${CIKTI}"
InstallDir "$PROGRAMFILES64\KolayExpert"
RequestExecutionLevel admin
SetCompressor /SOLID lzma
ShowInstDetails show
BrandingText "KolayExpert ${SURUM}"
VIProductVersion "${SURUM}.0"
VIAddVersionKey "ProductName" "KolayExpert"
VIAddVersionKey "FileDescription" "KolayExpert SolidWorks eklentisi kurulumu"
VIAddVersionKey "FileVersion" "${SURUM}"
VIAddVersionKey "LegalCopyright" "KolayExpert"

!define MUI_ICON "kolayexpert.ico"
!define MUI_UNICON "kolayexpert.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TEXT "KolayExpert ${SURUM} SolidWorks eklentisi bu bilgisayara kurulacak.$\r$\n$\r$\nDevam etmeden önce SolidWorks'ü kapatın.$\r$\n$\r$\nDaha önce kurulduysa program güncellenir, maliyet ayarlarınız korunur."
!define MUI_FINISHPAGE_TEXT "Kurulum tamamlandı.$\r$\n$\r$\nSolidWorks'ü açın; şeritte KolayExpert sekmesi görünür. Görünmezse Araçlar > Eklentiler menüsünde KolayExpert'i işaretleyin."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Turkish"

; SolidWorks açıkken DLL kilitlidir: kapanana kadar sor
!macro SwKapali
  ${Do}
    nsExec::ExecToStack 'cmd /c tasklist /NH /FI "IMAGENAME eq SLDWORKS.exe" | findstr /I "SLDWORKS.exe"'
    Pop $0
    Pop $1
    ${If} $0 != 0
      ${ExitDo}
    ${EndIf}
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "SolidWorks açık. Çalışmanızı kaydedip SolidWorks'ü kapatın, sonra Yeniden Dene'ye basın." /SD IDCANCEL IDRETRY +2
    Abort
  ${Loop}
!macroend

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "KolayExpert 64 bit Windows gerektirir." /SD IDOK
    Abort
  ${EndIf}
  SetRegView 64
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  ${If} $0 < 528040
    MessageBox MB_OK|MB_ICONSTOP ".NET Framework 4.8 bulunamadı. Windows Update'ten veya Microsoft'un sitesinden kurup tekrar deneyin." /SD IDOK
    Abort
  ${EndIf}
  ReadRegStr $0 HKLM "${KALDIR}" "InstallLocation"
  ${If} $0 != ""
    StrCpy $INSTDIR $0
  ${EndIf}
  !insertmacro SwKapali
FunctionEnd

Section "KolayExpert"
  SetRegView 64
  SetOutPath "$INSTDIR"
  File "${KAYNAK}/KolayExpert.dll"
  File "${KAYNAK}/SolidWorks.Interop.sldworks.dll"
  File "${KAYNAK}/SolidWorks.Interop.swconst.dll"
  File "${KAYNAK}/SolidWorks.Interop.swpublished.dll"
  SetOutPath "$INSTDIR\Icons"
  File "${KAYNAK}/Icons/*.png"

  ; Program Files'a normal kullanıcı yazamaz: yalnız ayar klasörüne Users (S-1-5-32-545) değiştirme izni
  CreateDirectory "$INSTDIR\MaliyetAyarlar"
  nsExec::ExecToLog '"$SYSDIR\icacls.exe" "$INSTDIR\MaliyetAyarlar" /grant *S-1-5-32-545:(OI)(CI)M'
  Pop $0

  SetOutPath "$INSTDIR"
  DetailPrint "SolidWorks'e kaydediliyor..."
  nsExec::ExecToLog '"${REGASM}" /nologo /codebase "$INSTDIR\KolayExpert.dll"'
  Pop $0
  ${If} $0 != 0
    MessageBox MB_OK|MB_ICONSTOP "KolayExpert SolidWorks'e kaydedilemedi (RegAsm kodu: $0). Ayrıntılar kurulum penceresinde." /SD IDOK
    SetErrorLevel 2
    Abort "Kayıt başarısız."
  ${EndIf}

  WriteUninstaller "$INSTDIR\Kaldir.exe"
  WriteRegStr HKLM "${KALDIR}" "DisplayName" "KolayExpert (SolidWorks eklentisi)"
  WriteRegStr HKLM "${KALDIR}" "DisplayVersion" "${SURUM}"
  WriteRegStr HKLM "${KALDIR}" "Publisher" "KolayExpert"
  WriteRegStr HKLM "${KALDIR}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${KALDIR}" "DisplayIcon" "$INSTDIR\Kaldir.exe"
  WriteRegStr HKLM "${KALDIR}" "UninstallString" '"$INSTDIR\Kaldir.exe"'
  WriteRegDWORD HKLM "${KALDIR}" "NoModify" 1
  WriteRegDWORD HKLM "${KALDIR}" "NoRepair" 1
SectionEnd

Function un.onInit
  !insertmacro SwKapali
FunctionEnd

Section "Uninstall"
  SetRegView 64
  nsExec::ExecToLog '"${REGASM}" /nologo /unregister "$INSTDIR\KolayExpert.dll"'
  Pop $0
  Delete "$INSTDIR\KolayExpert.dll"
  Delete "$INSTDIR\SolidWorks.Interop.sldworks.dll"
  Delete "$INSTDIR\SolidWorks.Interop.swconst.dll"
  Delete "$INSTDIR\SolidWorks.Interop.swpublished.dll"
  Delete "$INSTDIR\Icons\*.png"
  RMDir "$INSTDIR\Icons"
  MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "Maliyet ayarları ve fiyat listeniz de silinsin mi?" /SD IDNO IDNO ayarKalsin
    RMDir /r "$INSTDIR\MaliyetAyarlar"
  ayarKalsin:
  Delete "$INSTDIR\Kaldir.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKLM "${KALDIR}"
SectionEnd
