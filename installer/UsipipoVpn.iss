; Instalador de uSipipo VPN. Lo compila scripts\build-installer.ps1 (define AppVersion y, si se conoce, Pfn).
; Setup.exe lleva: MSIX firmado + certificado publico + Windows App Runtime 2.x (offline). Pide UAC una vez.
; /DLite: edicion Lite (usa el WireGuard oficial instalado): otro AppId y otro paquete, sin motor propio ni servicio auxiliar.
; Solo ASCII: Inno lee este archivo como ANSI (sin BOM).
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#ifdef Lite
  #define AppIdValue "{{B3D8A0C2-5E71-4F96-A1C4-7D20E9F63B58}"
  #define AppTitle "uSipipo VPN Lite"
  #define OutName "uSipipoVPN-Lite-Setup-"
  #define InstallScript "install-lite.ps1"
  #define UninstallScript "uninstall-lite.ps1"
#else
  #define AppIdValue "{{6E1B7C54-3F2A-4D8E-9B0C-5A7D2F91E4C3}"
  #define AppTitle "uSipipo VPN"
  #define OutName "uSipipoVPN-Setup-"
  #define InstallScript "install.ps1"
  #define UninstallScript "uninstall.ps1"
#endif

[Setup]
AppId={#AppIdValue}
AppName={#AppTitle}
AppVersion={#AppVersion}
AppPublisher=usipipo-team y tasalo-team
DefaultDirName={autopf}\{#AppTitle}
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\dist
OutputBaseFilename={#OutName}{#AppVersion}
SetupIconFile=..\src\UsipipoVpn\Assets\AppIcon.ico
UninstallDisplayIcon={app}\AppIcon.ico
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=no

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Files]
; Carga util: se extrae a {tmp} (no se copia a {app}) y la instala el script de instalacion.
Source: "stage\*"; Flags: dontcopy
Source: "{#UninstallScript}"; DestDir: "{app}\setup"
Source: "..\src\UsipipoVpn\Assets\AppIcon.ico"; DestDir: "{app}"

[UninstallRun]
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\setup\{#UninstallScript}"""; Flags: runhidden waituntilterminated; RunOnceId: "QuitarUsipipo"

#ifdef Pfn
[Run]
Filename: "{win}\explorer.exe"; Parameters: "shell:AppsFolder\{#Pfn}!App"; Description: "{cm:LaunchProgram,{#AppTitle}}"; Flags: nowait postinstall skipifsilent runasoriginaluser
#endif

[Code]
#ifdef Lite
// La edicion Lite no trae motor: levanta el tunel con el WireGuard oficial. Se avisa antes de instalar si falta.
function InitializeSetup(): Boolean;
begin
  Result := True;
  if not FileExists(ExpandConstant('{commonpf64}\WireGuard\wireguard.exe')) then
    Result := SuppressibleMsgBox('uSipipo VPN Lite necesita WireGuard instalado (https://www.wireguard.com/install/).' + #13#10 +
      'No se ha encontrado. Puedes instalarlo despues, pero la app no podra conectar hasta entonces.' + #13#10#13#10 +
      'Continuar con la instalacion?', mbConfirmation, MB_YESNO, IDYES) = IDYES;
end;
#endif

procedure CurStepChanged(CurStep: TSetupStep);
var
  Code: Integer;
begin
  if CurStep = ssInstall then
  begin
    WizardForm.StatusLabel.Caption := 'Instalando {#AppTitle} (puede tardar un minuto)...';
    ExtractTemporaryFiles('*');
    if (not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
          '-NoProfile -ExecutionPolicy Bypass -File "' + ExpandConstant('{tmp}\{#InstallScript}') + '" -StageDir "' + ExpandConstant('{tmp}') + '"',
          '', SW_HIDE, ewWaitUntilTerminated, Code)) or (Code <> 0) then
    begin
      SuppressibleMsgBox('No se pudo instalar {#AppTitle}.' + #13#10 + 'Detalles: ' + ExpandConstant('{%TEMP}\usipipo-setup.log'), mbError, MB_OK, IDOK);
      Abort;
    end;
  end;
end;
