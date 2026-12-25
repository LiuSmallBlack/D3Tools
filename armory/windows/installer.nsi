Unicode True
!include "MUI2.nsh"
!include "x64.nsh"
!define APPNAME "暗黑3配装工坊"
!define UNKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\D3Armory"
Name "${APPNAME}"
OutFile "${DEST}"
InstallDir "$LOCALAPPDATA\Programs\D3Armory"
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetCompressorDictSize 32
ShowInstDetails show
VIProductVersion "1.4.0.0"
VIAddVersionKey /LANG=2052 "ProductName" "${APPNAME}"
VIAddVersionKey /LANG=2052 "FileDescription" "暗黑3配装工坊安装程序"
VIAddVersionKey /LANG=2052 "FileVersion" "1.4.0"
VIAddVersionKey /LANG=2052 "LegalCopyright" "D3 Armory"
!define MUI_ICON "${PAYLOAD}/resources/app/armory.ico"
!define MUI_UNICON "${PAYLOAD}/resources/app/armory.ico"
!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\D3Armory.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"
Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "请使用 64 位 Windows 10 或更高版本。"
    Abort
  ${EndIf}
FunctionEnd
Section "安装"
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  File /r "${PAYLOAD}/*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortCut "$DESKTOP\${APPNAME}.lnk" "$INSTDIR\D3Armory.exe"
  CreateShortCut "$SMPROGRAMS\${APPNAME}.lnk" "$INSTDIR\D3Armory.exe"
  WriteRegStr HKCU "${UNKEY}" "DisplayName" "${APPNAME}"
  WriteRegStr HKCU "${UNKEY}" "DisplayVersion" "1.4.0"
  WriteRegStr HKCU "${UNKEY}" "DisplayIcon" "$INSTDIR\D3Armory.exe"
  WriteRegStr HKCU "${UNKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${UNKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNKEY}" "NoRepair" 1
SectionEnd
Section "Uninstall"
  SetShellVarContext current
  Delete "$DESKTOP\${APPNAME}.lnk"
  Delete "$SMPROGRAMS\${APPNAME}.lnk"
  DeleteRegKey HKCU "${UNKEY}"
  !include "${CLEANUP}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
