; Per-user installer. It needs no administrator rights and makes no network connection.
; Built by scripts/build-release.sh, which passes VERSION, SOURCE (the published app), OUTPUT, and FILES (generated delete list).
Unicode true
SetCompressor /SOLID lzma
!include MUI2.nsh
!include x64.nsh
!include WinVer.nsh
!include FileFunc.nsh

!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\GrammarMaster"
Name "GrammarMaster"
OutFile "${OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\GrammarMaster"
InstallDirRegKey HKCU "${KEY}" "InstallLocation"
RequestExecutionLevel user
BrandingText "GrammarMaster ${VERSION}"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "GrammarMaster"
VIAddVersionKey "FileDescription" "GrammarMaster Setup"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "MIT License"

!define MUI_ICON "../src/GrammarMaster.App/Assets/GrammarMaster.ico"
!define MUI_UNICON "../src/GrammarMaster.App/Assets/GrammarMaster.ico"
!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "../LICENSE"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\GrammarMaster.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"

; The app holds this mutex while it runs. Replacing files under a running app would damage the installation.
!macro StopIfRunning un
Function ${un}StopIfRunning
  again:
  System::Call 'kernel32::OpenMutex(i 0x100000, i 0, t "GrammarMaster.Running") p.r0'
  ${If} $0 P<> 0
    System::Call 'kernel32::CloseHandle(p r0)'
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "GrammarMaster is open. Close it, and then select Retry." /SD IDCANCEL IDRETRY again
    SetErrorLevel 2
    Abort
  ${EndIf}
FunctionEnd
!macroend
!insertmacro StopIfRunning ""
!insertmacro StopIfRunning "un."

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "GrammarMaster needs a 64-bit edition of Windows." /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_ICONSTOP "GrammarMaster needs Windows 10 or 11." /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}
  Call StopIfRunning
FunctionEnd

Section
  ; An earlier version removes exactly the files that it installed. User data lives elsewhere and is not touched.
  ReadRegStr $1 HKCU "${KEY}" "InstallLocation"
  ${If} $1 != ""
  ${AndIf} ${FileExists} "$1\Uninstall.exe"
    ExecWait '"$1\Uninstall.exe" /S _?=$1' $2
    ${If} $2 != 0
      MessageBox MB_ICONSTOP "The earlier version could not be removed. Nothing was changed." /SD IDOK
      SetErrorLevel 4
      Abort
    ${EndIf}
    Delete "$1\Uninstall.exe"
    RMDir "$1"
  ${EndIf}
  SetOutPath "$INSTDIR"
  File "${SOURCE}/*.*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateDirectory "$SMPROGRAMS\GrammarMaster"
  CreateShortcut "$SMPROGRAMS\GrammarMaster\GrammarMaster.lnk" "$INSTDIR\GrammarMaster.exe"
  CreateShortcut "$SMPROGRAMS\GrammarMaster\Uninstall GrammarMaster.lnk" "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "${KEY}" "DisplayName" "GrammarMaster"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${KEY}" "Publisher" "GrammarMaster"
  WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\GrammarMaster.exe"
  WriteRegStr HKCU "${KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${KEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
  ${GetSize} "$INSTDIR" "/S=0K" $0 $1 $2
  WriteRegDWORD HKCU "${KEY}" "EstimatedSize" $0
SectionEnd

Function un.onInit
  Call un.StopIfRunning
FunctionEnd

Section "Uninstall"
  ; Take the daily reminder out of the Windows Task Scheduler. After an upgrade the app sets it again when it starts.
  ${If} ${FileExists} "$INSTDIR\GrammarMaster.exe"
    ExecWait '"$INSTDIR\GrammarMaster.exe" --remove-reminder'
  ${EndIf}
  !include "${FILES}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  Delete "$SMPROGRAMS\GrammarMaster\GrammarMaster.lnk"
  Delete "$SMPROGRAMS\GrammarMaster\Uninstall GrammarMaster.lnk"
  RMDir "$SMPROGRAMS\GrammarMaster"
  DeleteRegKey HKCU "${KEY}"
  MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "Do you also want to delete your progress, notes, and backups? This cannot be undone." /SD IDNO IDNO done
    RMDir /r "$LOCALAPPDATA\GrammarMaster"
  done:
SectionEnd
