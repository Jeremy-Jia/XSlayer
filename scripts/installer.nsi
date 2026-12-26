Unicode true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!define UNKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\XSlayer"
Name "XSlayer"
OutFile "${OUTPUT_FILE}"
InstallDir "$LOCALAPPDATA\Programs\XSlayer"
InstallDirRegKey HKCU "${UNKEY}" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
Icon "..\XSlayer\app.ico"
UninstallIcon "..\XSlayer\app.ico"
VIProductVersion "${APP_VERSION}.0"
VIAddVersionKey /LANG=2052 "ProductName" "XSlayer"
VIAddVersionKey /LANG=2052 "FileDescription" "XSlayer Windows 安装程序"
VIAddVersionKey /LANG=2052 "FileVersion" "${APP_VERSION}"
VIAddVersionKey /LANG=2052 "LegalCopyright" "XSlayer contributors"
BrandingText "XSlayer"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "安装 XSlayer"
!define MUI_WELCOMEPAGE_TEXT "XSlayer 是本地音乐与视频播放器。安装包包含 WASAPI 音频输出、视频解码引擎和 .NET 运行时。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\XSlayer.exe"
!define MUI_FINISHPAGE_RUN_TEXT "启动 XSlayer"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"
!insertmacro MUI_LANGUAGE "English"
Function .onInit
  SetShellVarContext current
  ${IfNot} ${RunningX64}
    Abort "XSlayer 需要 64 位 Windows。"
  ${EndIf}
  ${IfNot} ${AtLeastWin10}
    Abort "XSlayer 需要 Windows 10 或更高版本。"
  ${EndIf}
FunctionEnd
Section
  SetOutPath "$INSTDIR"
  File "${PUBLISH_DIR}\XSlayer.exe"
  File "${PUBLISH_DIR}\libmpv-2.dll"
  File "${PUBLISH_DIR}\TagLibSharp.dll"
  SetOutPath "$INSTDIR\licenses"
  File "${PUBLISH_DIR}\licenses\*.txt"
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\XSlayer.lnk" "$INSTDIR\XSlayer.exe"
  WriteRegStr HKCU "${UNKEY}" "DisplayName" "XSlayer"
  WriteRegStr HKCU "${UNKEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "${UNKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNKEY}" "DisplayIcon" "$INSTDIR\XSlayer.exe"
  WriteRegStr HKCU "${UNKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UNKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNKEY}" "NoRepair" 1
SectionEnd
Section "Uninstall"
  SetShellVarContext current
  ClearErrors
  Delete "$INSTDIR\XSlayer.exe"
  Delete "$INSTDIR\libmpv-2.dll"
  Delete "$INSTDIR\TagLibSharp.dll"
  ${If} ${Errors}
    MessageBox MB_ICONSTOP "请关闭 XSlayer 后重试卸载。"
    Abort
  ${EndIf}
  Delete "$INSTDIR\licenses\mpv-Copyright.txt"
  Delete "$INSTDIR\licenses\GPL-2.0.txt"
  Delete "$INSTDIR\licenses\LGPL-2.1.txt"
  Delete "$INSTDIR\licenses\FFmpeg-license.txt"
  Delete "$INSTDIR\licenses\THIRD-PARTY.txt"
  Delete "$INSTDIR\licenses\dotnet-license.txt"
  Delete "$INSTDIR\licenses\dotnet-notices.txt"
  Delete "$INSTDIR\licenses\wpf-license.txt"
  Delete "$INSTDIR\licenses\wpf-notices.txt"
  RMDir "$INSTDIR\licenses"
  Delete "$SMPROGRAMS\XSlayer.lnk"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${UNKEY}"
SectionEnd
