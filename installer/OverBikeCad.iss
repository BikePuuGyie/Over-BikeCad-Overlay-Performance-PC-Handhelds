#define AppName "Over BikeCad"
#define AppVer "1.4.2"
#define AppExe "OverBikeCad.exe"

[Setup]
AppId={{8F1C2B7A-5E3D-4C6A-9B1F-0D2E4A6B8C10}
AppName={#AppName}
AppVersion={#AppVer}
AppPublisher=Over BikeCad
DefaultDirName={autopf}\Over BikeCad
DefaultGroupName=Over BikeCad
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=overbikecadv1-4-2
SetupIconFile=..\src\Assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2/ultra64
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
WizardStyle=modern
CloseApplications=yes
UsePreviousAppDir=yes
UsePreviousTasks=yes
VersionInfoVersion=1.4.2.0

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
Name: "autostart"; Description: "Start Over BikeCad when I sign in"; Flags: unchecked

[Files]
Source: "..\src\Assets\Fonts\OFL.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\publish\OverBikeCad.exe"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion createallsubdirs

[Icons]
Name: "{group}\Over BikeCad"; Filename: "{app}\{#AppExe}"
Name: "{group}\Uninstall Over BikeCad"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Over BikeCad"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
; Admin apps can't use the normal Startup folder, so a sign-in task runs it elevated without a prompt
Filename: "schtasks.exe"; Parameters: "/Create /F /TN ""OverBikeCad"" /TR ""\""{app}\{#AppExe}\"""" /SC ONLOGON /RL HIGHEST"; Flags: runhidden; Tasks: autostart
Filename: "{app}\{#AppExe}"; Description: "Launch Over BikeCad"; Flags: postinstall nowait skipifsilent shellexec

[UninstallRun]
Filename: "taskkill.exe"; Parameters: "/F /IM {#AppExe}"; Flags: runhidden; RunOnceId: "KillApp"
Filename: "schtasks.exe"; Parameters: "/Delete /F /TN ""OverBikeCad"""; Flags: runhidden; RunOnceId: "DelTask"
