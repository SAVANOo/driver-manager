; Instalador Inno Setup do Driver Manager (DIST-05).
;
; Decisao registrada em docs/backlog-exploratorio.md §9: Inno Setup em vez de
; MSIX (sem identidade Store, instalacao por usuario e controle explicito do
; ciclo instalar -> atualizar -> desinstalar).
;
; Invariantes de dados:
; - O AppId e estavel entre versoes (upgrade limpo, uma unica entrada de
;   desinstalacao no registro do usuario).
; - Os arquivos do app ficam em {localappdata}\Programs\DriverManager e os
;   dados do usuario em {localappdata}\DriverManager (caminho do Core).
; - A desinstalacao remove APENAS o que foi instalado em {app}; nao existe
;   secao [UninstallDelete] apontando para {localappdata}\DriverManager.

#ifndef MyAppVersion
  #define MyAppVersion "0.0.0"
#endif

#ifndef SourceRoot
  #define SourceRoot "..\dist\win-x64"
#endif

#define MyAppName "Driver Manager"
#define MyAppPublisher "SAVANOo"
#define MyAppExeName "DriverManager.exe"
#define MyAppId "{{6A9B0E1C-4C7E-4D20-A3B5-2F8A1C9D4E77}"

[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\DriverManager
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=commandline
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist\installer
OutputBaseFilename=DriverManager-Setup-{#MyAppVersion}
SetupIconFile=..\src\DriverManager.Desktop\Assets\app.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
UsePreviousAppDir=yes
CloseApplications=yes
RestartApplications=no
VersionInfoVersion={#MyAppVersion}.0
VersionInfoProductVersion={#MyAppVersion}.0
VersionInfoProductName={#MyAppName}
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription=Instalador do {#MyAppName}

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na área de trabalho"; GroupDescription: "Atalhos:"; Flags: unchecked

[Files]
Source: "{#SourceRoot}\Desktop\DriverManager.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceRoot}\Cli\DriverManager.Cli.exe"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autoprograms}\{#MyAppName}\Driver Manager (CLI)"; Filename: "{app}\DriverManager.Cli.exe"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Iniciar {#MyAppName}"; Flags: nowait postinstall skipifsilent
