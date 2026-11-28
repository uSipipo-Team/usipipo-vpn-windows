<#
  Prueba de humo del MSIX INSTALADO: arranca la app y falla si muere o deja crash.log.
  Uso: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\smoke.ps1
  Existe porque el MSIX publicado se cerraba al arrancar (PublishTrimmed, S26) y en Debug nunca se veia.
#>
$pkg = Get-AppxPackage UsipipoTeam.UsipipoVpn
if (-not $pkg) { throw 'MSIX no instalado (scripts\install.ps1).' }
$log = Join-Path $env:LOCALAPPDATA "Packages\$($pkg.PackageFamilyName)\LocalState\crash.log"
Remove-Item $log -ErrorAction SilentlyContinue
Get-Process UsipipoVpn -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Process "shell:AppsFolder\$($pkg.PackageFamilyName)!App"
Start-Sleep 10
if (-not (Get-Process UsipipoVpn -ErrorAction SilentlyContinue)) { throw 'FALLO: la app no sigue viva a los 10 s.' }
if (Test-Path $log) { throw "FALLO: hay crash.log ($log)" }
'OK: la app arranca y sigue viva.'
