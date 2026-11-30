; Instalador de uSipipo VPN. Lo compila scripts\build-installer.ps1 (define AppVersion y, si se conoce, Pfn).
; Setup.exe lleva: MSIX firmado + certificado publico + Windows App Runtime 2.x (offline). Pide UAC una vez.
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif

[Setup]
AppId={{6E1B7C54-3F2A-4D8E-9B0C-5A7D2F91E4C3}
AppName=uSipipo VPN
AppVersion={#AppVersion}
AppPublisher=usipipo-team y tasalo-team
DefaultDirName={autopf}\uSipipo VPN
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\dist
OutputBaseFilename=uSipipoVPN-Setup-{#AppVersion}
SetupIconFile=..\src\UsipipoVpn\Assets\AppIcon.ico
UninstallDisplayIcon={app}\AppIcon.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
; Carga util: se extrae a {tmp} (no se copia a {app}) y la instala install.ps1.
Source: "stage\*"; Flags: dontcopy
Source: "uninstall.ps1"; DestDir: "{app}\setup"
Source: "..\src\UsipipoVpn\Assets\AppIcon.ico"; DestDir: "{app}"

[UninstallRun]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\setup\uninstall.ps1"""; Flags: runhidden waituntilterminated; RunOnceId: "QuitarUsipipo"

#ifdef Pfn
[Run]
Filename: "{win}\explorer.exe"; Parameters: "shell:AppsFolder\{#Pfn}!App"; Description: "{cm:LaunchProgram,uSipipo VPN}"; Flags: nowait postinstall skipifsilent runasoriginaluser
#endif

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
begin
  if CurStep = ssInstall then
  begin
    WizardForm.StatusLabel.Caption := 'Instalando uSipipo VPN (puede tardar un minuto)...';
    ExtractTemporaryFiles('*');
    if (not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
          '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{tmp}\install.ps1') + '" -StageDir "' + ExpandConstant('{tmp}') + '"',
          '', SW_HIDE, ewWaitUntilTerminated, Code)) or (Code <> 0) then
    begin
      SuppressibleMsgBox('No se pudo instalar uSipipo VPN.' + #13#10 + 'Detalles: ' + ExpandConstant('{%TEMP}\usipipo-setup.log'), mbError, MB_OK, IDOK);
      Abort;
    end;
  end;
end;
