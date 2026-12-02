#define MyAppName "ToddlerType"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "David Accola"
#define MyAppURL "https://github.com/DavidAccola/toddler-type"
#define MyAppExeName "ToddlerType.exe"
#define PublishDir "ToddlerType\bin\Release\net8.0-windows\win-x64\publish"

[Setup]
AppId={{B7C3D2E1-4F5A-4B8C-A1D2-E3F4A5B6C7D8}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={localappdata}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
; Allow user to optionally elevate to admin at install time.
; If they choose admin install, the Win+L disable registry entry is set.
; If they install without admin, everything else works fine — just no Win+L blocking.
PrivilegesRequiredOverridesAllowed=dialog
OutputDir=installer-output
OutputBaseFilename=ToddlerType Setup v{#MyAppVersion}
SetupIconFile=ToddlerType\assets\toddlertype.ico
VersionInfoVersion={#MyAppVersion}
Compression=lzma
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
CloseApplicationsFilter=*.exe
RestartApplications=no
ArchitecturesInstallIn64BitMode=x64compatible
ArchitecturesAllowed=x64compatible
MinVersion=10.0

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"

[Files]
Source: "{#PublishDir}\ToddlerType.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\D3DCompiler_47_cor3.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\PenImc_cor3.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\PresentationNative_cor3.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\vcruntime140_cor3.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\wpfgfx_cor3.dll"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Registry]
; Disable Win+L (Fn+F9) lock screen shortcut while ToddlerType is installed.
; Only applied when the installer is run as administrator (via the elevation dialog above).
; Automatically removed on uninstall.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Policies\System"; \
  ValueType: dword; ValueName: "DisableLockWorkstation"; ValueData: 1; \
  Flags: uninsdeletevalue; Check: IsAdminInstallMode

[Run]
; Launch ToddlerType after install
Filename: "{app}\{#MyAppExeName}"; Description: "Launch ToddlerType"; Flags: nowait postinstall skipifsilent
