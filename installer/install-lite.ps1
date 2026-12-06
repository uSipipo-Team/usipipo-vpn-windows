# Lo ejecuta Setup.exe Lite (elevado) con los archivos ya extraidos en -StageDir. Solo ASCII (PowerShell 5.1).
# Edicion Lite: sin motor propio ni servicio auxiliar (usa el WireGuard oficial).
# 1) confia en el certificado publico del paquete, 2) instala Windows App Runtime si falta, 3) instala el MSIX Lite,
# 4) con -InstallWireGuard y si WireGuard no esta instalado: lo descarga del sitio oficial y lo instala.
# Codigos de salida: 0 todo bien; 1 error (la app NO se instalo); 3 la app se instalo pero WireGuard no (el Setup lo avisa).
param([Parameter(Mandatory)][string]$StageDir, [switch]$InstallWireGuard)
$ErrorActionPreference = 'Stop'
$log = Join-Path $env:TEMP 'usipipo-setup.log'
Start-Transcript -Path $log -Force | Out-Null

# MSI oficial fijado por version y hash (https://www.wireguard.com/install/ -> "Browse MSIs"). Para actualizarlo: cambiar
# la version y el hash (Get-FileHash) y comprobar que la firma sigue siendo de WireGuard LLC.
$wgVersion = '1.1.1'
$wgSha256  = '7BFED60AD61B785C914B38B61555A975488E1D3EC472DBFB2FCDF498FCA75242'
$wgUrl     = "https://download.wireguard.com/windows-client/wireguard-amd64-$wgVersion.msi"

function Install-WireGuard {
    $msi = Join-Path $env:TEMP "wireguard-amd64-$wgVersion.msi"
    try {
        Write-Host "Descargando WireGuard $wgVersion de download.wireguard.com ..."
        & curl.exe -fL --retry 3 --connect-timeout 20 -sS -o $msi $wgUrl   # curl.exe viene con Windows 10 1803+ y 11
        if ($LASTEXITCODE -ne 0) { throw "no se pudo descargar WireGuard (curl $LASTEXITCODE)" }
        if ((Get-FileHash -Algorithm SHA256 -LiteralPath $msi).Hash -ne $wgSha256) { throw 'el hash de WireGuard no coincide con el fijado' }
        $sig = Get-AuthenticodeSignature -LiteralPath $msi
        if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch '^CN=WireGuard LLC,') { throw "la firma del MSI no es valida de WireGuard LLC (estado $($sig.Status))" }
        $p = Start-Process -FilePath "$env:SystemRoot\System32\msiexec.exe" -ArgumentList "/i `"$msi`" /qn /norestart" -Wait -PassThru
        if ($p.ExitCode -notin 0, 3010) { throw "msiexec devolvio $($p.ExitCode)" }
        if (-not (Test-Path (Join-Path $env:ProgramFiles 'WireGuard\wireguard.exe'))) { throw 'WireGuard no aparece tras instalarlo' }
        Write-Host 'WireGuard instalado.'
        return $true
    } catch {
        Write-Host "AVISO: no se pudo instalar WireGuard: $($_.Exception.Message)"
        return $false
    } finally { Remove-Item -LiteralPath $msi -Force -ErrorAction SilentlyContinue }
}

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

    # 4) WireGuard oficial (lo necesita la Lite para conectar). Un fallo aqui NO deshace la instalacion de la app.
    $code = 0
    if (Test-Path (Join-Path $env:ProgramFiles 'WireGuard\wireguard.exe')) {
        Write-Host 'WireGuard ya estaba instalado.'
    } elseif ($InstallWireGuard) {
        if (-not (Install-WireGuard)) { $code = 3 }
    } else {
        Write-Host 'AVISO: WireGuard oficial no esta instalado; la app no podra conectar hasta instalarlo.'
    }
} catch {
    Write-Host "ERROR: $($_.Exception.Message)"
    $code = 1
} finally { Stop-Transcript | Out-Null }
exit $code
