<#
  Empaqueta uSipipo VPN como MSIX firmado en dist\ y exporta el certificado publico (.cer) para confiar en el.
  Uso: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\package.ps1
  El .pfx y su contrasena viven FUERA del repo en %USERPROFILE%\.usipipo-signing (nunca se versionan).
  Para produccion: sustituir el certificado autofirmado por uno de una CA de confianza o Azure Trusted Signing
  (el Publisher del manifiesto debe coincidir con el sujeto del certificado) y firmar con timestamp: `winapp sign`.
  -Edition Lite: variante que usa el WireGuard oficial instalado (identidad UsipipoTeam.UsipipoVpnLite, sin motor propio); convive con la completa.
#>
param([ValidateSet('Full', 'Lite')][string]$Edition = 'Full')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$sign = Join-Path $env:USERPROFILE '.usipipo-signing'
# CI (release.yml) inyecta el certificado con USIPIPO_SIGN_PFX / USIPIPO_SIGN_PASSWORD; en local se usa %USERPROFILE%\.usipipo-signing.
$pfx = if ($env:USIPIPO_SIGN_PFX) { $env:USIPIPO_SIGN_PFX } else { Join-Path $sign 'usipipo-dev.pfx' }
if (-not (Test-Path $pfx)) { throw "Falta $pfx. Genera uno: winapp cert generate --manifest src\UsipipoVpn\Package.appxmanifest --output `"$pfx`" --password <clave> (guarda la clave en $sign\password.txt)" }
$pw = if ($env:USIPIPO_SIGN_PASSWORD) { $env:USIPIPO_SIGN_PASSWORD } else { (Get-Content (Join-Path $sign 'password.txt') -Raw).Trim() }

Push-Location $root
try {
    if ($Edition -eq 'Lite') {
        # MSBuild lee las variables de entorno como propiedades: define LITE y deja fuera el motor. El manifiesto se restaura en el finally.
        $env:Edition = 'Lite'
        $mf = Join-Path $root 'src\UsipipoVpn\Package.appxmanifest'
        $m = [IO.File]::ReadAllText($mf, [Text.Encoding]::UTF8)
        $orig = $m
        $m = $m.Replace('Name="UsipipoTeam.UsipipoVpn"', 'Name="UsipipoTeam.UsipipoVpnLite"').Replace('<DisplayName>uSipipo VPN</DisplayName>', '<DisplayName>uSipipo VPN Lite</DisplayName>').Replace('DisplayName="uSipipo VPN"', 'DisplayName="uSipipo VPN Lite"')
        [IO.File]::WriteAllText($mf, $m, (New-Object Text.UTF8Encoding($true)))
    }
    # winapp nombra el MSIX por el ensamblado (UsipipoVpn_<ver>_x64.msix), igual en ambas ediciones: la Lite se genera en una
    # carpeta temporal para no pisar el MSIX de la completa (en CI se compilan las dos seguidas).
    $outDir = if ($Edition -eq 'Lite') { Join-Path $root 'dist\lite-tmp' } else { Join-Path $root 'dist' }
    New-Item -ItemType Directory -Force $outDir | Out-Null
    winapp package src\UsipipoVpn\UsipipoVpn.csproj --arch x64 --cert $pfx --cert-password $pw --output $outDir
    if ($LASTEXITCODE -ne 0) { throw "winapp package fallo ($LASTEXITCODE)" }
    if ($Edition -eq 'Lite') {
        $ver = [regex]::Match($orig, 'Version="(\d+\.\d+\.\d+\.\d+)"').Groups[1].Value
        Move-Item (Join-Path $outDir "UsipipoVpn_${ver}_x64.msix") (Join-Path $root "dist\UsipipoVpnLite_${ver}_x64.msix") -Force
        Remove-Item -Recurse -Force $outDir
    }

    # Certificado PUBLICO (sin clave privada) para que otros equipos confien en el paquete.
    $cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($pfx, $pw)
    Export-Certificate -Cert $cert -FilePath (Join-Path $root 'dist\usipipo-dev.cer') | Out-Null

    # El empaquetado reescribe los lock files; no deben entrar en el commit.
    git checkout -- src/UsipipoVpn.Core/packages.lock.json src/UsipipoVpn/packages.lock.json tests/UsipipoVpn.Core.Tests/packages.lock.json 2>$null
}
finally {
    if ($Edition -eq 'Lite') { Remove-Item Env:Edition -ErrorAction SilentlyContinue; if ($orig) { [IO.File]::WriteAllText($mf, $orig, (New-Object Text.UTF8Encoding($true))) } }
    Pop-Location
}
Get-ChildItem (Join-Path $root 'dist') | Select-Object Name, Length
