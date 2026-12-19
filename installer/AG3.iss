; Script do Inno Setup para gerar o instalador (Setup.exe) do AG3.
; Como gerar: instale o Inno Setup (https://jrsoftware.org/isinfo.php), publique o app
; (dotnet publish, ver publicar.ps1) e compile este arquivo com o ISCC.exe ou pelo
; Inno Setup Compiler (abrir este .iss e clicar em "Compile").
;
; IMPORTANTE: o desinstalador aqui NUNCA apaga %ProgramData%\AG3 (banco de dados e
; backups) — só remove os arquivos do programa. Os dados da loja ficam preservados
; mesmo que o AG3 seja desinstalado ou reinstalado.

#define MyAppName "AG3"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "AG3"
#define MyAppExeName "AG3.exe"
#define MyPublishDir "..\dist\AG3"

[Setup]
AppId={{B6E9B9B4-9E2C-4B6B-9E4C-AG3LOJAROUPAS}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir=..\dist
OutputBaseFilename=Setup
Compression=lzma
SolidCompression=yes
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
UninstallDisplayIcon={app}\{#MyAppExeName}
WizardStyle=modern

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Files]
Source: "{#MyPublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{group}\Desinstalar {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na área de trabalho"; GroupDescription: "Atalhos:"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Abrir o AG3 agora"; Flags: nowait postinstall skipifsilent

; Nenhuma seção [UninstallDelete] aponta para %ProgramData%\AG3 de propósito:
; o desinstalador padrão do Inno Setup só remove o que está em {app} (os arquivos
; do programa), nunca a pasta de dados/backups.
