; Yomio Windows installer (Inno Setup 6)
; Build: ISCC.exe /DMyAppVersion=1.0.24 wnacg.iss
; Expects the published app in ..\dist\WnacgDownloader-win-x64\

#define MyAppName "Yomio"
#ifndef MyAppVersion
  #define MyAppVersion "1.0.24"
#endif
#define MyAppPublisher "wnacg"
#define MyAppExeName "WnacgDownloader.exe"
#define MyAppId "{{8F4C2B5E-2D3A-4C7B-9F1A-6B8D0E2C4A31}"

[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\Yomio
DefaultGroupName=Yomio
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=..\dist
OutputBaseFilename=Yomio-Setup-{#MyAppVersion}
SetupIconFile=..\WnacgDownloader\Assets\app.ico
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#MyAppExeName}
ArchitecturesInstallIn64BitMode=x64compatible
ArchitecturesAllowed=x64compatible
CloseApplications=yes
SetupLogging=yes
VersionInfoVersion={#MyAppVersion}
VersionInfoDescription=Yomio 安装程序
VersionInfoProductName={#MyAppName}
VersionInfoCompany={#MyAppPublisher}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "..\dist\WnacgDownloader-win-x64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Yomio"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\Yomio"; Filename: "{app}\{#MyAppExeName}"; IconFilename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "启动 Yomio"; Flags: nowait postinstall skipifsilent
