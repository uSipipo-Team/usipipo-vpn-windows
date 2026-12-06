# Lo ejecuta Setup.exe Lite (elevado) con los archivos ya extraidos en -StageDir. Solo ASCII (PowerShell 5.1).
# Edicion Lite: sin motor propio ni servicio auxiliar (usa el WireGuard oficial, que el usuario instala aparte).
# 1) confia en el certificado publico del paquete, 2) instala Windows App Runtime si falta, 3) instala el MSIX Lite.
param([Parameter(Mandatory)][string]$StageDir)
$ErrorActionPreference = 'Stop'
$log = Join-Path $env:TEMP 'usipipo-setup.log'
Start-Transcript -Path $log -Force | Out-Null

try {
    # 1) Certificado: solo el .cer publico, solo en "Personas de confianza", solo si no esta ya.
    $cer = New-Object Security.Cryptography.X509Certificates.X509Certificate2 (Join-Path $StageDir 'usipipo.cer')
    if (-not (Get-ChildItem Cert:\LocalMachine\TrustedPeople | Where-Object Thumbprint -eq $cer.Thumbprint)) {
        Import-Certificate -FilePath (Join-Path $StageDir 'usipipo.cer') -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
        Write-Host 'Certificado confiado.'
    }

    # 2) Framework Windows App Runtime 2.x (el MSIX depende de el; un PC limpio no lo trae).
    $rt = Get-AppxPackage -Name 'Microsoft.WindowsAppRuntime.2' | Where-Object { $_.Version -ge [version]'2.7.0.0' -and $_.Architecture -eq 'X64' }
    if (-not $rt) {
        foreach ($n in 'Microsoft.WindowsAppRuntime.2.msix', 'Microsoft.WindowsAppRuntime.Main.2.msix',
                       'Microsoft.WindowsAppRuntime.Singleton.2.msix', 'Microsoft.WindowsAppRuntime.DDLM.2.msix') {
            try { Add-AppxPackage -Path (Join-Path $StageDir $n) }
            catch { if ($_.Exception.Message -notmatch '0x80073CFB') { throw } }  # ya instalado: seguir
        }
        Write-Host 'Windows App Runtime instalado.'
    }

    # 3) La app Lite. Un registro de desarrollo (winapp run) no se puede sustituir por uno empaquetado.
    # Ambas ediciones se ejecutan como UsipipoVpn.exe: solo se cierra la Lite (por ruta del paquete). Un tunel activo NO se toca.
    Get-Process -Name 'UsipipoVpn' -ErrorAction SilentlyContinue | Where-Object { $_.Path -like '*UsipipoTeam.UsipipoVpnLite_*' } | Stop-Process -Force
    Get-AppxPackage -Name 'UsipipoTeam.UsipipoVpnLite' | Where-Object IsDevelopmentMode | Remove-AppxPackage
    Add-AppxPackage -Path (Join-Path $StageDir 'app.msix') -ForceUpdateFromAnyVersion
    Write-Host 'uSipipo VPN Lite instalado.'
    if (-not (Test-Path (Join-Path $env:ProgramFiles 'WireGuard\wireguard.exe'))) {
        Write-Host 'AVISO: WireGuard oficial no esta instalado; la app no podra conectar hasta instalarlo.'
    }
    $code = 0
} catch {
    Write-Host "ERROR: $($_.Exception.Message)"
    $code = 1
} finally { Stop-Transcript | Out-Null }
exit $code
