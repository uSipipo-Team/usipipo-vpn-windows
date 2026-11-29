<#
  Genera UNA VEZ el certificado con el que se firman las versiones publicadas por .github/workflows/release.yml
  y lo guarda como secretos del repo (equivalente al keystore del APK de Android):
    WINDOWS_SIGNING_PFX_BASE64     el .pfx en base64
    WINDOWS_SIGNING_PFX_PASSWORD   su contrasena (aleatoria)
  Necesita permisos de administrador del repo para crear secretos (gh auth login). Con -PrintOnly no toca GitHub:
  deja el .pfx en -OutDir e imprime los comandos para que los ejecute quien tenga permisos.
  El Publisher del manifiesto (CN=usipipo-team) debe coincidir con el sujeto del certificado: no lo cambies a mano.
  IMPORTANTE: guarda el .pfx y la contrasena en un gestor de contrasenas. Si se pierde hay que generar otro y los testers
  tendran que confiar en el certificado nuevo (el Setup lo hace solo). Nunca lo subas al repo (.gitignore ya lo bloquea).
  Uso: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\new-signing-cert.ps1 [-Repo owner/repo] [-ValidDays 1825] [-PrintOnly]
#>
param(
    [string]$Repo = 'uSipipo-Team/usipipo-vpn-windows',
    [int]$ValidDays = 1825,
    [string]$OutDir = (Join-Path $env:USERPROFILE '.usipipo-signing-release'),
    [switch]$PrintOnly
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$pfx = Join-Path $OutDir 'usipipo-release.pfx'
if (Test-Path $pfx) { throw "Ya existe $pfx. No se sobrescribe un certificado de release; borralo a mano si de verdad quieres rotarlo." }
New-Item -ItemType Directory -Force $OutDir | Out-Null

# Contrasena aleatoria de 32 caracteres hex.
$pw = -join ((1..16) | ForEach-Object { '{0:x2}' -f (Get-Random -Maximum 256) })
winapp cert generate --manifest (Join-Path $root 'src\UsipipoVpn\Package.appxmanifest') --output $pfx --password $pw --valid-days $ValidDays
if ($LASTEXITCODE -ne 0) { throw 'winapp cert generate fallo' }
$b64 = [Convert]::ToBase64String([IO.File]::ReadAllBytes($pfx))
$cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($pfx, $pw)
Write-Host "Certificado: $($cert.Subject)  vence: $($cert.NotAfter.ToString('yyyy-MM-dd'))  huella SHA-1: $($cert.Thumbprint)"

if ($PrintOnly) {
    Set-Content (Join-Path $OutDir 'password.txt') $pw -Encoding ascii
    Set-Content (Join-Path $OutDir 'pfx.base64.txt') $b64 -Encoding ascii
    Write-Host "Guardados en $OutDir (password.txt y pfx.base64.txt). Crea los secretos con:"
    Write-Host "  Get-Content '$OutDir\pfx.base64.txt' -Raw | gh secret set WINDOWS_SIGNING_PFX_BASE64 --repo $Repo"
    Write-Host "  Get-Content '$OutDir\password.txt' -Raw | gh secret set WINDOWS_SIGNING_PFX_PASSWORD --repo $Repo"
    return
}
$b64 | gh secret set WINDOWS_SIGNING_PFX_BASE64 --repo $Repo
if ($LASTEXITCODE -ne 0) { throw 'no se pudo crear WINDOWS_SIGNING_PFX_BASE64 (necesitas ser admin del repo; usa -PrintOnly)' }
$pw | gh secret set WINDOWS_SIGNING_PFX_PASSWORD --repo $Repo
if ($LASTEXITCODE -ne 0) { throw 'no se pudo crear WINDOWS_SIGNING_PFX_PASSWORD' }
# Copia local de respaldo, FUERA del repo.
Set-Content (Join-Path $OutDir 'password.txt') $pw -Encoding ascii
Write-Host "Secretos creados en $Repo. Respaldo local: $OutDir (guardalo tambien en un gestor de contrasenas)."
