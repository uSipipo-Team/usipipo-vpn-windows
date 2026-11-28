# Instala el MSIX de desarrollo: confia en el certificado autofirmado (admin) y registra el paquete.
# Si hay un registro de desarrollo (winapp run) con el mismo nombre, lo quita antes, conservando state.json.
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$msix = Get-ChildItem (Join-Path $root 'dist') -Filter 'UsipipoVpn_*_x64.msix' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$cer  = Join-Path $root 'dist\usipipo-dev.cer'
if (-not $msix -or -not (Test-Path $cer)) { throw 'Falta dist\*.msix o dist\usipipo-dev.cer: ejecuta scripts\package.ps1' }

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $admin) {
    # Se reeleva a si mismo: un solo UAC.
    Start-Process powershell -Verb RunAs -Wait -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-File',"`"$PSCommandPath`""
    return
}

# Solo este certificado publico (nunca el .pfx) y solo en "Personas de confianza".
Import-Certificate -FilePath $cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null

# Un registro de desarrollo no se puede sustituir por uno empaquetado: hay que quitarlo.
# Quitar el paquete borra su carpeta de datos, asi que se copia state.json antes y se devuelve despues.
# Tambien se reinstala si ya hay un MSIX con la misma version (Add-AppxPackage no sobrescribe version igual).
$dev = Get-AppxPackage -Name 'UsipipoTeam.UsipipoVpn'
$backup = $null
if ($dev) {
    Get-Process -Name 'UsipipoVpn' -ErrorAction SilentlyContinue | Stop-Process -Force  # el tunel activo NO se toca
    $state = Join-Path $env:LOCALAPPDATA "Packages\$($dev.PackageFamilyName)\LocalState\state.json"
    if (Test-Path $state) { $backup = Join-Path $env:TEMP 'usipipo-state.json.bak'; Copy-Item $state $backup -Force }
    $dev | Remove-AppxPackage
}

Add-AppxPackage -Path $msix.FullName

if ($backup) {
    $pkg = Get-AppxPackage -Name 'UsipipoTeam.UsipipoVpn'
    $dir = Join-Path $env:LOCALAPPDATA "Packages\$($pkg.PackageFamilyName)\LocalState"
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    Copy-Item $backup (Join-Path $dir 'state.json') -Force
    Remove-Item $backup -Force
    Write-Host 'state.json restaurado (perfiles y rutas). El tema vuelve al valor por defecto: Ajustes.'
}
Write-Host "Instalado: $($msix.Name)"
