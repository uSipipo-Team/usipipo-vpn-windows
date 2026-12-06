<p align="center">
  <img src="assets/logo/usipipo-logo-1024.png" alt="Logotipo de uSipipo VPN" width="140">
</p>

# uSipipo VPN para Windows

![Windows 11](https://img.shields.io/badge/windows-11-0078D4)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![WinUI 3](https://img.shields.io/badge/WinUI-3-2563EB)
![Windows App SDK](https://img.shields.io/badge/Windows%20App%20SDK-2.7-2563EB)
![Tests](https://img.shields.io/badge/tests-230-3DDC84)
![License](https://img.shields.io/badge/license-MIT-000000)
![Estado](https://img.shields.io/badge/estado-preliminar-F59E0B)

## Aplicación profesional de WireGuard para Windows

**uSipipo VPN** es un cliente de red privada virtual nativo para Windows 11, construido con **Windows App SDK** y **WinUI 3**. Su propósito es ofrecer una experiencia ligera y mínima de conexión/desconexión WireGuard, con estadísticas en tiempo real, **split tunneling por sitio** y compatibilidad con perfiles cifrados con DPAPI.

La app gestiona túneles WireGuard mediante el motor oficial de WireGuard para Windows, sin escribir drivers ni código criptográfico propio. Todo el manejo de claves y perfiles se realiza de forma local, nunca se almacenan credenciales en servidores remotos y la telemetría está completamente ausente.

## Características principales

| Característica | Descripción |
|---|---|
| **Motor WireGuard oficial** | Sin drivers propios ni código criptográfico; usa `wireguard-windows` y `wireguard-nt`. |
| **Split tunneling por sitio** | Modos `Excluir` (todo IPv4 menos destinos) y `Solo` (solo los destinos). Soporta dominios, IP y bloques CIDR. |
| **Perfiles cifrados con DPAPI** | Claves privadas y `.conf` cifrados con DPAPI del usuario actual (`%LOCALAPPDATA%\UsipipoVpn\`). |
| **Estadísticas en tiempo real** | Sondeo de `wg show <iface> dump` (cada ~2 s, solo cuando la ventana está visible). |
| **Tema claro/oscuro/sistema** | Mica, paleta corporativa uSipipo, ApplicationView. |
| **Empaquetado MSIX y Setup.exe** | Instalador Inno Setup con certificado de firma (fuera del repo). |
| **Sin cuentas, sin telemetría** | No hay servidor de control, no se recopilan datos de uso. |
| **Listas de bloqueo integradas** | AdGuard DNS, OISD, StevenBlack, DandelionSprout, EasyList y EasyPrivacy. |

## Arquitectura

- **UsipipoVpn.Core** (net10.0, sin UI, todo con tests) — lógica pura: parser/serializador de `.conf`, split tunneling, enmascarado de claves, filtros DNS.
- **UsipipoVpn** (WinUI 3, MVVM con CommunityToolkit.Mvvm) — capa de presentación, NavigationView (Inicio · Rutas · Registros · Ajustes · Acerca de).
- **tests/UsipipoVpn.Core.Tests** — 230 tests xUnit que cubren configuración, motor, túneles, bloqueo DNS y rutas.

## Ediciones e instalación

Hay dos instaladores (`Setup.exe`) en la sección *Releases*; elige uno:

| Edición | Instalador | Cómo levanta el túnel | Requisito previo |
|---|---|---|---|
| **Completa** | `uSipipoVPN-Setup-<versión>.exe` | Motor propio embebido + servicio auxiliar: conecta sin pedir permisos cada vez. | Ninguno (lleva todo dentro). |
| **Lite** | `uSipipoVPN-Lite-Setup-<versión>.exe` | El **WireGuard oficial** instalado en el equipo. Pide permiso de administrador (UAC) al conectar y desconectar. | **WireGuard instalado.** |

> **La edición Lite necesita WireGuard instalado.** Descárgalo del sitio oficial: <https://www.wireguard.com/install/>.
> Si no lo tienes, el instalador Lite te ofrece **descargarlo e instalarlo automáticamente** (casilla marcada por defecto; solo aparece si WireGuard no está en el equipo). La descarga viene de `download.wireguard.com`, con versión y hash SHA-256 fijados y firma de WireGuard LLC comprobada antes de instalar. Si falla, la app queda instalada y el instalador te avisa de que lo instales a mano; sin WireGuard la app no puede conectar.

**¿Cuál elegir?** Si Windows tiene *Smart App Control* activado (viene así en los equipos con Windows 11 recién instalado), bloquea el motor propio de la edición Completa porque todavía no está firmado con un certificado de confianza pública. En ese caso usa la **Lite**, que solo ejecuta el `wireguard.exe` oficial, firmado por WireGuard.

Los instaladores están firmados con un certificado propio de usipipo-team (no de una autoridad pública), por lo que SmartScreen puede mostrar un aviso la primera vez: *Más información → Ejecutar de todos modos*.

## Requisitos

- Windows 11 (de 64 bits; no funciona en modo S)
- .NET SDK 10 (versión fijada en `global.json`)
- Windows App SDK
- Modo de programador activado
- WinApp CLI ≥ 0.7 (opcional, para empaquetado y pruebas)

## Inicio rápido

```powershell
# 1. Compilar (sin advertencias) y pasar los tests
dotnet build UsipipoVpn.slnx -warnaserror
dotnet test tests/UsipipoVpn.Core.Tests

# 2. Ejecutar en modo desarrollo
winapp run src/UsipipoVpn --detach --json

# 3. Preparar el motor WireGuard (descarga con hashes fijados)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\fetch-engine.ps1
```

## Capturas

![Inicio conectado](docs/screenshots/inicio-conectado.png)
![Inicio desconectado](docs/screenshots/inicio-desconectado.png)
![Rutas](docs/screenshots/rutas.png)
![Ajustes de bloqueo](docs/screenshots/ajustes-bloqueador.png)

*Todas las capturas muestran la interfaz sin datos sensibles del servidor.*

## Privacidad y seguridad

- **Perfiles cifrados en el equipo** con DPAPI (ámbito usuario): solo se guarda un `.conf.dpapi`, el `.conf` original no se toca.
- **Túnel temporal** escrito en `ProgramData\uSipipoVpn\run`, con acceso restringido para el usuario actual, SYSTEM y Administradores; se borra al desconectar.
- **Los registros nunca incluyen claves** (`PrivateKey` y `PresharedKey` se enmascaran) ni la salida de procesos.
- **Sin telemetría, sin analítica y sin publicidad.**
- **Dependencias fijadas** con `packages.lock.json` (restauración bloqueada en CI), auditoría de vulnerabilidades de NuGet y Dependabot.

## Licencia

**MIT License** — © 2026 usipipo-team y tasalo-team.

See the [`LICENSE`](LICENSE) file for full terms.

## Colaboradores

Gracias a las siguientes organizaciones por su apoyo:

- [usipipo-team](https://github.com/usipipo-team)
- [tasalo-team](https://github.com/TASALO-TEAM)
- [ersus93](https://github.com/ersus93)

## Cómo contribuir

1. **Fork** el repositorio.
2. Crea una rama con tu característica: `git checkout -b feat/mi-caracteristica`.
3. **Commits** con formato Conventional Commits (`feat(tunel): …`, `fix(app): …`, `docs: …`).
4. Activa el hook una vez por clon: `git config core.hooksPath .githooks`.
5. La lógica nueva va en `UsipipoVpn.Core` con test primero.
6. Antes de abrir el Pull Request: `dotnet build UsipipoVpn.slnx -warnaserror` y `dotnet test` en verde.
7. **Nunca** subas un `.conf` real, claves, `*.pfx`, capturas con la IP de tu servidor ni binarios del motor. El `.gitignore` los excluye.

El trabajo en este repositorio es multiagente: el estado vivo está en `docs/HANDOFF.md` (interno, no versionado), las decisiones en `docs/PLAN.md` (interno, no versionado) y las reglas para agentes en [`AGENTS.md`](AGENTS.md).

## Créditos

- [WireGuard](https://www.wireguard.com/), [wireguard-windows](https://git.zx2c4.com/wireguard-windows/) y [WireGuardNT](https://www.wireguard.com/): el motor del túnel. «WireGuard» es una marca registrada de Jason A. Donenfeld.
- [AdGuard](https://adguard.com/), [OISD](https://oisd.nl/), [StevenBlack/hosts](https://github.com/StevenBlack/hosts), [Peter Lowe](https://pgl.yoyo.org/adservers/), [EasyList](https://easylist.to/), [uBlock Origin / uAssets](https://github.com/uBlockOrigin/uAssets), [URLhaus](https://urlhaus.abuse.ch/) (vía [malware-filter](https://gitlab.com/malware-filter/malware-filter)) y [DandelionSprout/adfilt](https://github.com/DandelionSprout/adfilt) (AntiMalware): listas de bloqueo.
- [Windows App SDK](https://learn.microsoft.com/windows/apps/windows-app-sdk/), [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) y [Inno Setup](https://jrsoftware.org/isinfo.php).


## Dependabot

Este repositorio utiliza **Dependabot** para mantener actualizadas las dependencias de forma automática.

- **Ecosistemas monitoreados:** NuGet, GitHub Actions, Windows Store.
- **Frecuencia:** Actualizaciones semanales.
- **PRs automáticos:** Se crean hasta 4 pull requests por ecosistema con mensajes de commit prefijados (`build(deps)` y `ci(deps)`).
- **Revisiones:** Asignadas al equipo `usipipo` de forma configurada.
- **Ignoradas:** Actualizaciones de parche menor en dependencias directas e indirectas, y parches en flujos de trabajo de GitHub Actions.

Los pull requests de Dependabot están diseñados para ser seguros y no romper el build: todos los cambios pasan por `dotnet build UsipipoVpn.slnx -warnaserror` y `dotnet test` en el repositorio antes de ser mergeados.

---

*Desarrollada por usipipo-team y tasalo-team.*