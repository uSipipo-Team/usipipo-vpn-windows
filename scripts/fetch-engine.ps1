# SPDX-License-Identifier: MIT
# Prepara el MOTOR WireGuard propio de uSipipo VPN (sin el cliente oficial instalado).
# Produce engine\amd64\{tunnel.dll, wireguard.dll, usipipo-engine.exe} y SHA256SUMS.txt.
# Todo fijado: version + hash. Si algo no coincide, se detiene.
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\fetch-engine.ps1
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'   # sin esto Invoke-WebRequest (PS 5.1) tarda una eternidad en archivos grandes
$root  = Split-Path -Parent $PSScriptRoot
$work  = Join-Path $root '.engine-tmp'
$out   = Join-Path $root 'engine\amd64'

# --- Versiones fijadas (cambiarlas es una decision: actualizar tambien docs/PLAN.md) ---
$wgntVersion = '1.1'
$wgntSha256  = 'DCEB30A9BC4BE48CCE0F74160FC88A585A2C2627366E8F846FC6658F9038DACE'
$wgwinTag    = 'v1.1.1'
$wgwinCommit = 'f0605c3e3dcc5ff801e19158fd6255378b99e17c'
# Toolchain: URLs y hashes tomados del build.bat de wireguard-windows en la etiqueta fijada.
# (No usamos ese build.bat: descarga con curl desde un espejo que respondio 404 y compila todo el cliente.)
$goUrl   = 'https://go.dev/dl/go1.27.1.windows-amd64.zip'
$goSha   = 'A3911B5E0E1B1053F25ED0675F4C1C6AAD1E2BFCF253DF2B9BE4CAABD2EDD95D'
$llvmUrl = 'https://github.com/mstorsjo/llvm-mingw/releases/download/20260311/llvm-mingw-20260311-ucrt-x86_64.zip'
$llvmSha = 'DD4C67D98959479C7BE2FB6709BA074475991590848CB9D0EB2620BE06B182E1'

New-Item -ItemType Directory -Force $work, $out | Out-Null

function Get-Pinned([string]$url, [string]$sha, [string]$dest) {
    $ok = (Test-Path $dest) -and ((Get-FileHash $dest -Algorithm SHA256).Hash -eq $sha)
    if (-not $ok) {   # falta o quedo incompleto: se baja de nuevo y se verifica
        curl.exe -fL --retry 3 -sS -o $dest $url   # curl.exe viene con Windows 11; Invoke-WebRequest no escribia nada en archivos grandes
        if ($LASTEXITCODE -ne 0) { Remove-Item $dest -Force -ErrorAction SilentlyContinue; throw "descarga fallida: $url" }
        if ((Get-FileHash $dest -Algorithm SHA256).Hash -ne $sha) { Remove-Item $dest -Force; throw "hash distinto al fijado: $url" }
    }
}

# 1) wireguard.dll (driver) - zip oficial, hash fijado + firma Authenticode de WireGuard LLC
$zip = Join-Path $work 'wg-nt.zip'
Get-Pinned "https://download.wireguard.com/wireguard-nt/wireguard-nt-$wgntVersion.zip" $wgntSha256 $zip
$x = Join-Path $work 'x'
if (-not (Test-Path $x)) { Expand-Archive $zip $x -Force }
$wgDll = Join-Path $x 'wireguard-nt\bin\amd64\wireguard.dll'
$sig = Get-AuthenticodeSignature $wgDll
if ($sig.Status -ne 'Valid' -or $sig.SignerCertificate.Subject -notmatch 'O=WireGuard LLC') { throw 'wireguard.dll: firma no valida' }

# 2) fuente de wireguard-windows en la etiqueta fijada (MIT)
$src = Join-Path $work 'wgwin'
if (-not (Test-Path $src)) {
    git -c advice.detachedHead=false clone -q --depth 1 --branch $wgwinTag https://github.com/WireGuard/wireguard-windows.git $src
}
if ((git -C $src rev-parse HEAD).Trim() -ne $wgwinCommit) { throw 'wireguard-windows: commit distinto al fijado' }

# 3) toolchain (Go + llvm-mingw) con hash fijado
$tc = Join-Path $work 'toolchain'
$goDir = Join-Path $tc 'go'
$llvmDir = Join-Path $tc 'llvm'
New-Item -ItemType Directory -Force $tc | Out-Null
if (-not (Test-Path "$goDir\bin\go.exe")) {
    Get-Pinned $goUrl $goSha (Join-Path $work 'go.zip')
    tar -xf (Join-Path $work 'go.zip') -C $tc
    if ($LASTEXITCODE -ne 0) { throw 'no se pudo extraer Go' }
}
if (-not (Test-Path "$llvmDir\bin\x86_64-w64-mingw32-gcc.exe")) {
    Get-Pinned $llvmUrl $llvmSha (Join-Path $work 'llvm.zip')
    New-Item -ItemType Directory -Force $llvmDir | Out-Null
    tar -xf (Join-Path $work 'llvm.zip') -C $llvmDir --strip-components 1
    if ($LASTEXITCODE -ne 0) { throw 'no se pudo extraer llvm-mingw' }
}
$gcc = Join-Path $llvmDir 'bin\x86_64-w64-mingw32-gcc.exe'

# 4) tunnel.dll (solo amd64): mismos comandos que embeddable-dll-service\build.bat
$tun = Join-Path $src 'embeddable-dll-service\amd64\tunnel.dll'
if (-not (Test-Path $tun)) {
    $env:GOROOT = $goDir; $env:GOPATH = Join-Path $work 'gopath'; $env:GOTOOLCHAIN = 'local'
    $env:GOOS = 'windows'; $env:GOARCH = 'amd64'; $env:CGO_ENABLED = '1'
    $env:CC = 'x86_64-w64-mingw32-gcc'
    $env:CGO_CFLAGS = '-O3 -Wall -Wno-unused-function -Wno-switch -std=gnu11 -DWINVER=0x0A00'
    $env:PATH = "$goDir\bin;$llvmDir\bin;$env:PATH"
    Push-Location (Join-Path $src 'embeddable-dll-service')
    try {
        New-Item -ItemType Directory -Force amd64 | Out-Null
        go build -buildmode c-shared -ldflags='-w -s' -trimpath -o amd64\tunnel.dll
        if ($LASTEXITCODE -ne 0) { throw 'go build fallo' }
        Remove-Item amd64\tunnel.h -ErrorAction SilentlyContinue
    } finally { Pop-Location }
    if (-not (Test-Path $tun)) { throw 'tunnel.dll no se genero' }
}

# 5) anfitrion del servicio (C, ~20 KB, sin runtime)
$engExe = Join-Path $out 'usipipo-engine.exe'
& $gcc -municode -Os -s -static -Wall -o $engExe (Join-Path $root 'src\engine-host\main.c')
if ($LASTEXITCODE -ne 0) { throw 'no compila usipipo-engine.exe' }

Copy-Item $tun $out -Force
Copy-Item $wgDll $out -Force
Copy-Item (Join-Path $x 'wireguard-nt\LICENSE.txt') (Join-Path $out 'LICENSE-wireguard-nt.txt') -Force
Copy-Item (Join-Path $src 'COPYING') (Join-Path $out 'LICENSE-wireguard-windows.txt') -Force -ErrorAction SilentlyContinue

Get-ChildItem $out -File | Where-Object Name -ne 'SHA256SUMS.txt' |
    ForEach-Object { '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash, $_.Name } |
    Set-Content (Join-Path $out 'SHA256SUMS.txt') -Encoding ascii
Get-Content (Join-Path $out 'SHA256SUMS.txt')
