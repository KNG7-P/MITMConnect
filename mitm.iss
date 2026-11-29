; -- MITMConnect 64-bit Inno Setup Script --

#define MyAppName "MITMConnect"
#ifndef MyAppVersion
  #define MyAppVersion "1.3.0"
#endif
#define MyAppPublisher "@King_Network7"
#define MyAppURL "https://t.me/King_network7"
#define MyAppExeName "MITMConnect.exe"

#ifndef TargetArch
  #define TargetArch "x64"
#endif
#ifndef SourcePath
  #define SourcePath "dist\staging-" + TargetArch
#endif
#ifndef OutputDir
  #define OutputDir "dist"
#endif
#ifndef MyIcon
  #define MyIcon "MITMConnect\icon.ico"
#endif
#ifndef OutputBaseFilename
  #define OutputBaseFilename "MITMConnect_v" + MyAppVersion + "_Setup_" + TargetArch
#endif

[Setup]
AppId={{91FB7CA1-FBF9-447A-BF36-CAB83CAE535D}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
SetupIconFile={#MyIcon}
#if TargetArch == "x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
DisableProgramGroupPage=yes
PrivilegesRequired=admin
CloseApplications=yes
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
OutputDir={#OutputDir}
OutputBaseFilename={#OutputBaseFilename}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#SourcePath}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "netsh"; Parameters: "advfirewall firewall delete rule name=""MITMConnect Xray Core"""; Flags: runhidden waituntilterminated
Filename: "netsh"; Parameters: "advfirewall firewall add rule name=""MITMConnect Xray Core"" dir=in action=allow program=""{app}\Core\xray.exe"" enable=yes profile=any"; Flags: runhidden waituntilterminated
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent runascurrentuser

[UninstallRun]
Filename: "netsh"; Parameters: "advfirewall firewall delete rule name=""MITMConnect Xray Core"""; Flags: runhidden waituntilterminated

[Code]
function InitializeSetup(): Boolean;
var
  ResultCode: Integer;
begin
  Exec('taskkill.exe', '/F /IM MITMConnect.exe /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Exec('taskkill.exe', '/F /IM xray.exe /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := True;
end;
