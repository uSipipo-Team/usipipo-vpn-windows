# Instala el MSIX de desarrollo: confia en el certificado autofirmado (admin) y registra el paquete.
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
Add-AppxPackage -Path $msix.FullName
Write-Host "Instalado: $($msix.Name)"
