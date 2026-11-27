<#
.SYNOPSIS
  Calcula la siguiente versión de uSipipo VPN a partir de etiquetas vX.Y.Z y Conventional Commits.
  Misma lógica que scripts/next-version.sh del repo Android (usipipo-vpn). La versión NUNCA se escribe a mano.
.DESCRIPTION
  - Sin etiquetas vX.Y.Z: 0.1.0.
  - Etiqueta base = la más alta por semver. Se analizan los commits desde ella:
      `tipo!:` o pie BREAKING CHANGE -> MAYOR (si el mayor es 0, salta el MENOR: 1.0.0 es decisión manual)
      si no, algún `feat:` -> MENOR; si no -> PARCHE.
  - Cada componente debe ser < 1000. Si no, falla (código != 0), nunca imprime una versión ambigua.
  Salida por stdout: solo la versión. Avisos/errores por stderr.
  Uso: $v = ./scripts/next-version.ps1     ->  dotnet build -p:Version=$v
#>
$ErrorActionPreference = 'Stop'
$Initial = [version]'0.1.0'
$Max = 1000

if (-not (git tag --list 'v*.*.*')) { git fetch --tags --force 2>$null | Out-Null }   # clones shallow de CI

$base = git tag --list 'v*.*.*' | Where-Object { $_ -match '^v(\d+)\.(\d+)\.(\d+)$' } |
    ForEach-Object { [pscustomobject]@{ Tag = $_; V = [version]($_.Substring(1)) } } |
    Sort-Object V -Descending | Select-Object -First 1

if (-not $base) { $Initial.ToString(); return }

$msgs = git log "$($base.Tag)..HEAD" --format='%B%x1e' | Out-String
$commits = $msgs -split [char]0x1e | Where-Object { $_.Trim() }
$breaking = $commits | Where-Object { $_ -match '(?m)^[a-z]+(\([^)]*\))?!:' -or $_ -match '(?m)^BREAKING[ -]CHANGE:' }
$feat = $commits | Where-Object { $_ -match '(?m)^feat(\([^)]*\))?!?:' }

$v = $base.V
if ($breaking -and $v.Major -gt 0) { $n = @(($v.Major + 1), 0, 0) }
elseif ($breaking -or $feat)       { $n = @($v.Major, ($v.Minor + 1), 0) }
else                               { $n = @($v.Major, $v.Minor, ($v.Build + 1)) }

if ($n | Where-Object { $_ -ge $Max }) { [Console]::Error.WriteLine("Componente >= $Max en $($n -join '.')"); exit 1 }
$n -join '.'
