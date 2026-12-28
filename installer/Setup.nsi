Unicode true
!include "FileFunc.nsh"
!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\{8F1C2B7A-5E3D-4C6A-9B1F-0D2E4A6B8C10}_is1"
!define APP "Over BikeCad"
!define BIN "OverBikeCad.exe"
!define MUI_ICON "..\src\Assets\app.ico"
!define MUI_UNICON "..\src\Assets\app.ico"
Name "Over BikeCad 1.4.2"
OutFile "..\dist\overbikecadv1-4-2.exe"
InstallDir "$PROGRAMFILES64\Over BikeCad"
RequestExecutionLevel admin
ManifestDPIAware true
SetCompressor /SOLID zlib
CRCCheck force
VIProductVersion 1.4.2.0
VIAddVersionKey "ProductName" "Over BikeCad"
VIAddVersionKey "FileDescription" "Over BikeCad 1.4.2 Setup"
VIAddVersionKey "FileVersion" "1.4.2.0"
VIAddVersionKey "ProductVersion" "1.4.2"
VIAddVersionKey "LegalCopyright" "BikeCad"
!define MUI_WELCOMEPAGE_TEXT "Install Over BikeCad 1.4.2 for Windows x64.$\r$\n$\r$\nExit Over BikeCad from the system tray before continuing. Your existing overlay preferences and benchmark reports will be kept."
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\OverBikeCad.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

!macro CheckRunning
  check:
  System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "OverBikeCad.SingleInstance") p.r0'
  StrCmp $0 0 ready
  System::Call 'kernel32::CloseHandle(p r0)'
  MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "Exit Over BikeCad from the system tray, then click Retry." /SD IDCANCEL IDRETRY check
  Abort
  ready:
!macroend

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "Windows x64 is required."
    Abort
  ${EndIf}
  SetRegView 64
  SetShellVarContext all
  ReadRegStr $0 HKLM "${KEY}" "InstallLocation"
  StrCmp $0 "" done
  IfFileExists "$0\OverBikeCad.exe" 0 done
  StrCpy $INSTDIR "$0"
  done:
FunctionEnd

Section "Over BikeCad 1.4.2 (required)" Main
  SectionIn RO
  !insertmacro CheckRunning
  SetRegView 64
  SetShellVarContext all
  SetOutPath "$INSTDIR"
  SetOverwrite on
  File "..\publish\OverBikeCad.exe"
  File "..\src\Assets\Fonts\OFL.txt"
  WriteUninstaller "$INSTDIR\Uninstall-OverBikeCad.exe"
  CreateDirectory "$SMPROGRAMS\Over BikeCad"
  CreateShortcut "$SMPROGRAMS\Over BikeCad\Over BikeCad.lnk" "$INSTDIR\OverBikeCad.exe"
  CreateShortcut "$SMPROGRAMS\Over BikeCad\Uninstall Over BikeCad.lnk" "$INSTDIR\Uninstall-OverBikeCad.exe"
  WriteRegStr HKLM "${KEY}" "DisplayName" "Over BikeCad 1.4.2"
  WriteRegStr HKLM "${KEY}" "DisplayVersion" "1.4.2"
  WriteRegStr HKLM "${KEY}" "Publisher" "Over BikeCad"
  WriteRegStr HKLM "${KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${KEY}" "DisplayIcon" "$INSTDIR\OverBikeCad.exe"
  WriteRegStr HKLM "${KEY}" "UninstallString" '"$INSTDIR\Uninstall-OverBikeCad.exe"'
  WriteRegStr HKLM "${KEY}" "QuietUninstallString" '"$INSTDIR\Uninstall-OverBikeCad.exe" /S'
  WriteRegDWORD HKLM "${KEY}" "NoModify" 1
  WriteRegDWORD HKLM "${KEY}" "NoRepair" 1
  FileOpen $1 "$INSTDIR\OverBikeCad.exe" r
  FileSeek $1 0 END $0
  FileClose $1
  IntOp $0 $0 / 1024
  WriteRegDWORD HKLM "${KEY}" "EstimatedSize" $0
SectionEnd

Section /o "Desktop shortcut"
  CreateShortcut "$DESKTOP\Over BikeCad.lnk" "$INSTDIR\OverBikeCad.exe"
SectionEnd
Section /o "Start Over BikeCad at sign-in"
  nsExec::ExecToStack '"$SYSDIR\schtasks.exe" /Create /F /TN "OverBikeCad" /TR "\"$INSTDIR\OverBikeCad.exe\"" /SC ONLOGON /RL HIGHEST'
  Pop $0
  Pop $1
  StrCmp $0 0 +2
  MessageBox MB_ICONEXCLAMATION "Could not enable sign-in startup. $1"
SectionEnd
Section "Uninstall"
  !insertmacro CheckRunning
  SetRegView 64
  SetShellVarContext all
  nsExec::Exec '"$SYSDIR\schtasks.exe" /Delete /F /TN "OverBikeCad"'
  Pop $0
  Delete "$DESKTOP\Over BikeCad.lnk"
  Delete "$SMPROGRAMS\Over BikeCad\Over BikeCad.lnk"
  Delete "$SMPROGRAMS\Over BikeCad\Uninstall Over BikeCad.lnk"
  RMDir "$SMPROGRAMS\Over BikeCad"
  Delete "$INSTDIR\OverBikeCad.exe"
  Delete "$INSTDIR\OFL.txt"
  Delete "$INSTDIR\Uninstall-OverBikeCad.exe"
  DeleteRegKey HKLM "${KEY}"
  RMDir "$INSTDIR"
SectionEnd
