# Lo ejecuta el desinstalador Lite (elevado). Solo ASCII (PowerShell 5.1).
# Quita la app Lite. Lo compartido con la edicion completa (certificado, datos de ejecucion) solo se quita si la completa no esta instalada.
# NO toca el WireGuard oficial ni el framework Windows App Runtime.
$ErrorActionPreference = 'Continue'
Get-Process -Name 'UsipipoVpn' -ErrorAction SilentlyContinue | Where-Object { $_.Path -like '*UsipipoTeam.UsipipoVpnLite_*' } | Stop-Process -Force

Get-AppxPackage -AllUsers -Name 'UsipipoTeam.UsipipoVpnLite' | Remove-AppxPackage -AllUsers

if (-not (Get-AppxPackage -AllUsers -Name 'UsipipoTeam.UsipipoVpn')) {
    Remove-Item -Recurse -Force (Join-Path $env:ProgramData 'uSipipoVpn') -ErrorAction SilentlyContinue
    Get-ChildItem Cert:\LocalMachine\TrustedPeople | Where-Object Subject -eq 'CN=usipipo-team' | Remove-Item -ErrorAction SilentlyContinue
}
exit 0
