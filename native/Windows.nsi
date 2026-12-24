Unicode True
RequestExecutionLevel user
!include "MUI2.nsh"
!include "LogicLib.nsh"
!define UNINSTALL "Software\Microsoft\Windows\CurrentVersion\Uninstall\MediaHubly"
Name "MediaHubly"
OutFile "${DEST}\MediaHubly-Windows-x64-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\MediaHubly"
SetCompressor /SOLID lzma
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\app\MediaHubly.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "PortugueseBR"

Section
  SetShellVarContext current
  SetOutPath "$INSTDIR\incoming"
  File /r /x "*.pdb" "${SOURCE}\*"
  SetOutPath "$INSTDIR"
  IfFileExists "$INSTDIR\app\MediaHubly.exe" 0 activate
  RMDir /r "$INSTDIR\previous"
  StrCpy $0 0
  retry:
    ClearErrors
    Rename "$INSTDIR\app" "$INSTDIR\previous"
    IfErrors 0 activate
    Sleep 500
    IntOp $0 $0 + 1
    IntCmp $0 30 failed retry failed
  activate:
    ClearErrors
    Rename "$INSTDIR\incoming" "$INSTDIR\app"
    IfErrors 0 installed
    Rename "$INSTDIR\previous" "$INSTDIR\app"
  failed:
    MessageBox MB_ICONSTOP "Feche o MediaHubly e tente novamente."
    Abort
  installed:
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    WriteRegStr HKCU "${UNINSTALL}" "DisplayName" "MediaHubly"
    WriteRegStr HKCU "${UNINSTALL}" "DisplayVersion" "${VERSION}"
    WriteRegStr HKCU "${UNINSTALL}" "DisplayIcon" "$INSTDIR\app\MediaHubly.exe"
    WriteRegStr HKCU "${UNINSTALL}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    SetOutPath "$INSTDIR\app"
    CreateShortcut "$SMPROGRAMS\MediaHubly.lnk" "$INSTDIR\app\MediaHubly.exe"
    CreateShortcut "$DESKTOP\MediaHubly.lnk" "$INSTDIR\app\MediaHubly.exe"
    RMDir /r "$INSTDIR\previous"
    IfSilent 0 done
    Exec '"$INSTDIR\app\MediaHubly.exe"'
  done:
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  Delete "$SMPROGRAMS\MediaHubly.lnk"
  Delete "$DESKTOP\MediaHubly.lnk"
  DeleteRegKey HKCU "${UNINSTALL}"
  RMDir /r "$INSTDIR\app"
  RMDir /r "$INSTDIR\incoming"
  RMDir /r "$INSTDIR\previous"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
