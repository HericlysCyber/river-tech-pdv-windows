#define AppName "River Tech PDV"
#define AppVersion "0.1.1"
#define AppPublisher "River Tech"
#define PublishDir AddBackslash(SourcePath) + "publish"
#define UpdaterPublishDir AddBackslash(SourcePath) + "updater-publish"

[Setup]
AppId={{9EAF7F42-2C8A-4F31-93E5-123456789001}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
DefaultDirName={autopf}\River Tech\PDV
DefaultGroupName=River Tech PDV
OutputDir=installer
OutputBaseFilename=Instalador_River_Tech_PDV_{#AppVersion}
SetupIconFile=rivertech.ico
UninstallDisplayIcon={app}\RiverTech.PDV.exe
ArchitecturesInstallIn64BitMode=x64
ArchitecturesAllowed=x64
PrivilegesRequired=admin
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
CloseApplicationsFilter=RiverTech.PDV.exe

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na Área de Trabalho"; GroupDescription: "Atalhos adicionais:"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
Source: "{#UpdaterPublishDir}\*"; DestDir: "{app}\Updater"; Flags: recursesubdirs ignoreversion

[Icons]
Name: "{group}\River Tech PDV"; Filename: "{app}\RiverTech.PDV.exe"
Name: "{autodesktop}\River Tech PDV"; Filename: "{app}\RiverTech.PDV.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\RiverTech.PDV.exe"; Description: "Abrir River Tech PDV"; Flags: postinstall nowait skipifsilent
