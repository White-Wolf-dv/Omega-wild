; =============================================================================
;  Omega Wild — Inno Setup Script (Compatible with Inno Setup 6.3+ & 7.1.1)
;  Place this file in the root folder of the OmegaWild project (next to .csproj)
; =============================================================================

#define MyAppName "Omega Wild"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "White-Wolf-dv"
#define MyAppURL "https://github.com/White-Wolf-dv/OmegaWild"
#define MyAppExeName "OmegaWild.exe"
#define PublishDir "bin\Release\net11.0-windows\win-x64\publish"

[Setup]
AppId={{B64AB694-8D21-4AA1-972C-675933492013}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}

DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
DisableProgramGroupPage=yes

; Allow per-user installation without requiring administrator elevation
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog

; Target 64-bit Windows systems
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

; Output installer settings
OutputDir=Installer
OutputBaseFilename=OmegaWild-Setup-{#MyAppVersion}-x64
SetupIconFile=Assets\omega-wild.ico
UninstallDisplayIcon={app}\{#MyAppExeName}

; Compression & visual style
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

; Automatically close running instance during upgrade/uninstall
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "{#PublishDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
