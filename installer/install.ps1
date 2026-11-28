# Lo ejecuta Setup.exe (elevado) con los archivos ya extraidos en -StageDir. Solo ASCII (PowerShell 5.1).
# 1) confia en el certificado publico del paquete, 2) instala Windows App Runtime si falta, 3) instala el MSIX,
# 4) instala el motor en Program Files y el servicio auxiliar (asi la app conecta sin pedir UAC cada vez).
param([Parameter(Mandatory)][string]$StageDir)
$ErrorActionPreference = 'Stop'
$log = Join-Path $env:TEMP 'usipipo-setup.log'
Start-Transcript -Path $log -Force | Out-Null

function Stop-Svc([string]$name) {
    sc.exe stop $name 2>&1 | Out-Null   # si no existe o ya esta parado, sc.exe devuelve error: se ignora
    for ($i = 0; $i -lt 50; $i++) {
        $s = Get-Service -Name $name -ErrorAction SilentlyContinue
        if (-not $s -or $s.Status -eq 'Stopped') { break }
        Start-Sleep -Milliseconds 200
    }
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

    # 3) La app. Un registro de desarrollo (winapp run) no se puede sustituir por uno empaquetado.
    Get-Process -Name 'UsipipoVpn' -ErrorAction SilentlyContinue | Stop-Process -Force   # el tunel activo NO se toca
    Get-AppxPackage -Name 'UsipipoTeam.UsipipoVpn' | Where-Object IsDevelopmentMode | Remove-AppxPackage
    Add-AppxPackage -Path (Join-Path $StageDir 'app.msix') -ForceUpdateFromAnyVersion
    Write-Host 'uSipipo VPN instalado.'

    # 4) Motor propio en Program Files (solo un administrador puede escribir ahi) + servicio auxiliar.
    $engDir = Join-Path $env:ProgramFiles 'uSipipo VPN\engine'
    # Sus exe estan en uso mientras corren y no se pueden sustituir: se paran el auxiliar y los tuneles propios
    # (un tunel activo se corta al actualizar; la app lo recupera al reconectar).
    Stop-Svc 'uSipipoVpnHelper'
    Get-CimInstance Win32_Service | Where-Object { $_.Name -like 'WireGuardTunnel$*' -and $_.PathName -like "*$engDir*" } | ForEach-Object {
        Stop-Svc $_.Name
        sc.exe delete $_.Name | Out-Null
    }
    New-Item -ItemType Directory -Force $engDir | Out-Null
    $sums = @{}
    Get-Content (Join-Path $StageDir 'SHA256SUMS.txt') | ForEach-Object {
        if ($_ -match '^([0-9A-Fa-f]{64})\s+(\S+)$') { $sums[$Matches[2]] = $Matches[1].ToUpper() }
    }
    foreach ($f in 'tunnel.dll', 'wireguard.dll', 'LICENSE-wireguard-nt.txt', 'LICENSE-wireguard-windows.txt', 'usipipo-engine.exe') {
        $d = Join-Path $engDir $f
        Copy-Item -LiteralPath (Join-Path $StageDir $f) -Destination $d -Force
        if ((Get-FileHash -Algorithm SHA256 -LiteralPath $d).Hash -ne $sums[$f]) {
            Remove-Item -LiteralPath $d -Force
            throw "hash incorrecto: $f"
        }
    }
    # El auxiliar solo atiende al usuario que usa el equipo (dueno de la sesion), no a todos.
    $sid = $null
    $ex = Get-CimInstance Win32_Process -Filter "Name='explorer.exe'" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($ex) { $sid = (Invoke-CimMethod -InputObject $ex -MethodName GetOwnerSid).Sid }
    if (-not $sid) { $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value }
    & (Join-Path $engDir 'usipipo-engine.exe') /installhelper $sid
    if ($LASTEXITCODE -ne 0) { throw "no se pudo instalar el servicio auxiliar (codigo $LASTEXITCODE)" }
    Write-Host 'Motor y servicio auxiliar instalados.'
    $code = 0
} catch {
    Write-Host "ERROR: $($_.Exception.Message)"
    $code = 1
} finally { Stop-Transcript | Out-Null }
exit $code
