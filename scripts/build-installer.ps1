<#
  Construye el instalador dist\uSipipoVPN-Setup-<version>.exe (Inno Setup) con todo lo necesario para un PC limpio:
  el MSIX firmado, el certificado publico y el Windows App Runtime 2.x (de la cache de NuGet, firmado por Microsoft).
  Uso: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\build-installer.ps1 [-Package]
  -Package: ejecuta antes scripts\package.ps1 (regenera el MSIX). -Edition Lite: Setup de la edicion Lite (dist\uSipipoVPN-Lite-Setup-<version>.exe, sin motor ni servicio; usa el WireGuard oficial). Requiere Inno Setup 6 (winget install JRSoftware.InnoSetup --scope user).
#>
param([switch]$Package, [ValidateSet('Full', 'Lite')][string]$Edition = 'Full')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if ($Package) { & (Join-Path $PSScriptRoot 'package.ps1') -Edition $Edition | Out-Null }

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Falta Inno Setup 6: winget install JRSoftware.InnoSetup --scope user' }

# Version: la del manifiesto (0.1.0.0 -> 0.1.0).
$manifest = Get-Content (Join-Path $root 'src\UsipipoVpn\Package.appxmanifest') -Raw
if ($manifest -notmatch '<Identity[^>]*Version="(\d+)\.(\d+)\.(\d+)\.\d+"') { throw 'No se pudo leer la Version del manifiesto' }
$ver = "$($Matches[1]).$($Matches[2]).$($Matches[3])"

$lite = ($Edition -eq 'Lite')
$msixName = if ($lite) { "UsipipoVpnLite_$ver.0_x64.msix" } else { "UsipipoVpn_$ver.0_x64.msix" }
$msix = Join-Path $root "dist\$msixName"
$cer = Join-Path $root 'dist\usipipo-dev.cer'
if (-not (Test-Path $msix) -or -not (Test-Path $cer)) { throw "Falta ${msix} o ${cer}: ejecuta con -Package" }

# Windows App Runtime: misma version que el SDK del csproj.
$csproj = Get-Content (Join-Path $root 'src\UsipipoVpn\UsipipoVpn.csproj') -Raw
if ($csproj -notmatch 'Microsoft\.WindowsAppSDK"\s+Version="([\d\.]+)"') { throw 'No se pudo leer la version de WindowsAppSDK' }
$rtDir = Join-Path $env:USERPROFILE ".nuget\packages\microsoft.windowsappsdk.runtime\$($Matches[1])\tools\MSIX\win10-x64"
if (-not (Test-Path $rtDir)) { throw "Falta $rtDir (dotnet restore src\UsipipoVpn)" }

# Carga util plana en installer\stage (ignorada por git).
$stage = Join-Path $root 'installer\stage'
Remove-Item -Recurse -Force $stage -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $stage | Out-Null
Copy-Item $msix (Join-Path $stage 'app.msix')
Copy-Item $cer (Join-Path $stage 'usipipo.cer')
Copy-Item (Join-Path $rtDir '*.msix') $stage
$installName = if ($lite) { 'install-lite.ps1' } else { 'install.ps1' }
Copy-Item (Join-Path $root "installer\$installName") $stage
# Motor propio (tunnel.dll, wireguard.dll, usipipo-engine.exe, licencias, SHA256SUMS.txt): lo instala install.ps1 en Program Files.
# La edicion Lite no lleva motor.
if (-not $lite) {
    $eng = Join-Path $root 'engine\amd64'
    if (-not (Test-Path (Join-Path $eng 'usipipo-engine.exe'))) { throw 'Falta engine\amd64: ejecuta scripts\fetch-engine.ps1' }
    Copy-Item (Join-Path $eng '*') $stage
}

$defs = @("/DAppVersion=$ver")
$pkgName = if ($lite) { 'UsipipoTeam.UsipipoVpnLite' } else { 'UsipipoTeam.UsipipoVpn' }
if ($lite) { $defs += '/DLite' }
$pkg = Get-AppxPackage -Name $pkgName | Select-Object -First 1
if ($pkg) { $defs += "/DPfn=$($pkg.PackageFamilyName)" }  # para "Ejecutar uSipipo VPN" al terminar

& $iscc /Q @defs (Join-Path $root 'installer\UsipipoVpn.iss')
if ($LASTEXITCODE -ne 0) { throw "ISCC fallo ($LASTEXITCODE)" }

$out = Join-Path $root $(if ($lite) { "dist\uSipipoVPN-Lite-Setup-$ver.exe" } else { "dist\uSipipoVPN-Setup-$ver.exe" })
Get-Item $out | Select-Object Name, @{n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }
"SHA256: $((Get-FileHash $out -Algorithm SHA256).Hash)"
