# Lo ejecuta el desinstalador (elevado). Solo ASCII (PowerShell 5.1).
# Quita la app, el motor propio y su servicio de tunel, los datos de ejecucion y el certificado. NO toca el WireGuard oficial.
$ErrorActionPreference = 'Continue'
Get-Process -Name 'UsipipoVpn' -ErrorAction SilentlyContinue | Stop-Process -Force

# Servicios de tunel que son NUESTROS (el binario vive en nuestra carpeta), no los del WireGuard oficial.
$engine = Join-Path $env:ProgramFiles 'uSipipo VPN\engine'

# Servicio auxiliar (conecta/desconecta sin UAC): se para y se borra antes de quitar su exe.
sc.exe stop uSipipoVpnHelper | Out-Null
for ($i = 0; $i -lt 50; $i++) {
    $h = Get-Service -Name uSipipoVpnHelper -ErrorAction SilentlyContinue
    if (-not $h -or $h.Status -eq 'Stopped') { break }
    Start-Sleep -Milliseconds 200
}
sc.exe delete uSipipoVpnHelper | Out-Null
Get-CimInstance Win32_Service | Where-Object { $_.Name -like 'WireGuardTunnel$*' -and $_.PathName -like "*$engine*" } | ForEach-Object {
    sc.exe stop $_.Name | Out-Null
    Start-Sleep 2
    sc.exe delete $_.Name | Out-Null
}

Get-AppxPackage -AllUsers -Name 'UsipipoTeam.UsipipoVpn' | Remove-AppxPackage -AllUsers

Remove-Item -Recurse -Force $engine -ErrorAction SilentlyContinue
Remove-Item -Recurse -Force (Join-Path $env:ProgramData 'uSipipoVpn') -ErrorAction SilentlyContinue
Get-ChildItem Cert:\LocalMachine\TrustedPeople | Where-Object Subject -eq 'CN=usipipo-team' | Remove-Item -ErrorAction SilentlyContinue
# El framework Windows App Runtime es compartido con otras apps: no se quita.
exit 0
