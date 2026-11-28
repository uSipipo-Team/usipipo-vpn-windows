<p align="center">
  <img src="assets/logo/usipipo-logo-1024.png" alt="Logotipo de uSipipo VPN" width="140">
</p>

# uSipipo VPN para Windows

**Cliente WireGuard nativo para Windows 11.**
Importa el `.conf` de tu servidor, conecta con un botón y decide qué webs van por la VPN y cuáles no. Sin cuenta, sin telemetría y sin depender de la app oficial de WireGuard.

![Windows 11](https://img.shields.io/badge/windows-11-0078D4)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![WinUI 3](https://img.shields.io/badge/WinUI-3-2563EB)
![Windows App SDK](https://img.shields.io/badge/Windows%20App%20SDK-2.7-2563EB)
![Tests](https://img.shields.io/badge/tests-230-3DDC84)
![Estado](https://img.shields.io/badge/estado-preliminar-F59E0B)

> **Estado: versión preliminar (0.1.x).** La app, el filtro de anuncios y el instalador funcionan en el equipo de desarrollo. Falta probar el instalador en un PC limpio y firmar con un certificado de una CA de confianza (ver [Instalación](#instalación)).

Es el hermano de escritorio de [uSipipo VPN para Android](https://github.com/usipipo/usipipo-vpn): mismo `.conf`, misma idea (un botón y datos útiles) y la misma paleta de colores.

<p align="center">
  <img src="docs/screenshots/inicio-conectado.png" alt="Pantalla de Inicio conectada: mapa con la región del servidor iluminada, tiempo de conexión, tráfico protegido con gráfica, bloqueo de anuncios y rutas" width="900">
</p>

## Qué es

uSipipo VPN para Windows es una app de escritorio (WinUI 3 / Windows App SDK) que gestiona túneles WireGuard propios. Importa el `.conf` que te da tu servidor, conecta y te cuenta qué pasa: tiempo conectado, tráfico, velocidad, servidor y país.

No hay cuenta, ni servidor de control, ni telemetría. La app solo habla con tu servidor y, cuando lo pides, con las listas de bloqueo públicas y con `ipwho.is` para ubicar el servidor en el mapa. Para ubicarlo consulta la IP **del servidor**, nunca la tuya.

## Funcionalidades

| Sección | Qué hace |
| --- | --- |
| **Inicio** | Botón de encendido con ondas animadas, mapa de puntos con la región del servidor iluminada, tiempo de conexión, tráfico protegido (total, bajada y subida, velocidad media y pico), gráfica de los últimos 60 s, servidor y país. Selector de perfiles y de tema (sistema, claro u oscuro). |
| **Rutas** | *Split tunneling* por sitio: «todo por la VPN, excepto estos destinos» o «solo estos destinos por la VPN». Acepta dominios, IP y bloques CIDR. Un dominio que no se pueda resolver se omite y queda anotado en Registros; la conexión sigue. |
| **Bloqueo de anuncios** | Filtro DNS local que se activa con la VPN. Se combinan varias listas a la vez (AdGuard DNS filter, OISD, StevenBlack, Peter Lowe, EasyList, EasyPrivacy, uBlock filters, uBlock badware, URLhaus, AntiMalware). Se descargan de internet y se renuevan cada 3 días. Admite reglas propias, con excepciones `@@`. |
| **Registros** | Estado de la conexión y registro de eventos, como en la app oficial de WireGuard. Copiar y limpiar. Los mensajes nunca incluyen claves. |
| **Ajustes** | 10 paletas de color (claro y oscuro), estilo de la gráfica (línea o área), qué tarjetas se muestran en Inicio, listas del bloqueador, reglas propias, *Iniciar con Windows* y *Conectar al iniciar*. |
| **Bandeja del sistema** | Cerrar la ventana la oculta; el icono muestra un punto verde mientras hay conexión. |
| **Varios perfiles** | Importa tantos `.conf` como quieras y cambia entre ellos con el túnel parado. Las rutas y el bloqueador son globales, iguales para todos los perfiles. |

<p align="center">
  <img src="docs/screenshots/rutas.png" alt="Pantalla de Rutas" width="440">
  <img src="docs/screenshots/registros.png" alt="Pantalla de Registros" width="440">
</p>
<p align="center">
  <img src="docs/screenshots/ajustes-paletas.png" alt="Ajustes: paletas de color y estilo de gráfica" width="440">
  <img src="docs/screenshots/ajustes-bloqueador.png" alt="Ajustes: listas del bloqueador, reglas propias y sistema" width="440">
</p>

## Cómo funciona

- **Motor propio, sin la app oficial de WireGuard.** Usa el camino que documenta el proyecto WireGuard para embeber el túnel: el driver `wireguard.dll` (WireGuardNT) y `tunnel.dll`, compilada desde `wireguard-windows` en una etiqueta fijada. Un anfitrión mínimo en C (`usipipo-engine.exe`, unos 20 KB) los carga como servicio de Windows. No hay criptografía ni driver propios.
- **Un solo permiso de administrador.** El instalador registra un servicio auxiliar (`uSipipoVpnHelper`) que arranca con Windows y hace de puente: la app, sin privilegios, le pide conectar o desconectar por una tubería con nombre, y el servicio solo atiende a tu usuario. Si el servicio no está, la app avisa y conectar pedirá UAC.
- **Split tunneling = `AllowedIPs`.** Las rutas se traducen a los `AllowedIPs` del `.conf` temporal que usa el motor. Limitaciones conocidas: solo IPv4, los dominios se resuelven a IP al conectar (si un sitio cambia de IP hay que reconectar) y no hay reglas por aplicación.
- **Bloqueo de anuncios por DNS.** Con el bloqueo activo, la app arranca un resolvedor DNS local que filtra por listas y reenvía el resto por DoH, y apunta el DNS del túnel a él. Un filtro DNS bloquea dominios; no puede ocultar elementos de una página ni bloquear por ruta.
- **Consumo contenido.** Las estadísticas de Inicio solo se leen mientras la ventana está visible.

### Arquitectura

```
src/UsipipoVpn.Core/   Lógica sin interfaz (net10.0), con tests: parser de .conf, rutas,
                       filtro DNS y listas, estadísticas, paletas, estado persistente.
src/UsipipoVpn/        App WinUI 3 (MVVM con CommunityToolkit.Mvvm): vistas, ViewModels y
                       servicios de Windows (bandeja, perfiles cifrados, ejecutor del motor).
src/engine-host/       Anfitrión del servicio del túnel y servicio auxiliar (C).
tests/                 Tests del Core (xUnit).
installer/             Setup.exe con Inno Setup: MSIX, certificado, runtime y servicio.
scripts/               Motor, empaquetado, instalador, versionado y prueba de humo.
```

## Privacidad y seguridad

- **Los perfiles se cifran en el equipo** con DPAPI (ámbito usuario): lo que se guarda es un `.conf.dpapi`, no el `.conf`. Tu archivo original no se toca.
- **El `.conf` temporal** que necesita el motor mientras hay conexión se escribe en `ProgramData\uSipipoVpn\run`, con acceso solo para tu usuario, SYSTEM y Administradores, y se borra al desconectar. Si la app se cierra conectada, el temporal huérfano se limpia al arrancar.
- **Los registros no llevan claves** (`PrivateKey` y `PresharedKey` se enmascaran) ni la salida de los procesos.
- **Sin telemetría, sin analítica y sin publicidad.**
- **Dependencias fijadas** con `packages.lock.json` (restauración bloqueada en CI), auditoría de vulnerabilidades de NuGet y Dependabot.

Para reportar una vulnerabilidad lee [`SECURITY.md`](SECURITY.md).

## Instalación

### Setup.exe (recomendado)

`UsipipoVpn-Setup-<versión>.exe` lleva dentro todo lo necesario (la app, el motor, el servicio auxiliar, el Windows App Runtime y el certificado público de firma) y no necesita internet. Pide un único permiso de administrador, y se desinstala desde *Aplicaciones instaladas*.

> **Aviso:** hoy el paquete va firmado con un certificado **autofirmado** y el Setup no está firmado, así que Windows mostrará «Windows protegió su PC» (*Más información → Ejecutar de todos modos*) y el instalador añade ese certificado a las «Personas de confianza» del equipo. Es aceptable para pruebas propias, no para repartirlo. Para publicar hace falta un certificado de una CA de confianza, Azure Trusted Signing o la Microsoft Store.

Requisitos: Windows 11 de 64 bits (no funciona en modo S).

### Importar tu configuración

1. Abre uSipipo VPN y pulsa **Añadir configuración…**.
2. Elige el `.conf` de tu servidor WireGuard.
3. Pulsa el botón de encendido.

## Compilar desde el código

Requisitos: Windows 11, **.NET SDK 10** (versión fijada en `global.json`), Windows App SDK, [WinApp CLI](https://github.com/microsoft/WinAppCli) 0.7 o superior y el **Modo de programador** activado.

```powershell
# Compilar (sin advertencias) y pasar los tests
dotnet build UsipipoVpn.slnx -warnaserror
dotnet test tests/UsipipoVpn.Core.Tests

# Preparar el motor WireGuard (descarga con hashes fijados y compila tunnel.dll)
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\fetch-engine.ps1

# Ejecutar la app empaquetada
winapp run src/UsipipoVpn --detach
```

Los binarios del motor **no se versionan**: se regeneran con `fetch-engine.ps1`.

### Empaquetar y generar el instalador

```powershell
scripts\package.ps1            # MSIX firmado en dist\
scripts\smoke.ps1              # arranca el MSIX instalado y falla si la app muere
scripts\build-installer.ps1    # Setup.exe con Inno Setup 6 en dist\
```

`package.ps1` firma con un certificado de desarrollo que vive **fuera del repositorio** (`%USERPROFILE%\.usipipo-signing`). Nunca se versiona una clave privada ni un `.pfx`.

## Versiones

La versión nunca se escribe a mano: `scripts/next-version.ps1` la deriva de las etiquetas `vX.Y.Z` y de los commits convencionales, con la misma lógica que el repositorio de Android (empieza en 0.1.0 y cada número es menor que 1000).

## Contribuir

1. Crea una rama desde `main`: `feat/…`, `fix/…` o `docs/…`.
2. Commits convencionales, uno por cambio lógico: `feat(rutas): …`, `fix(app): …`, `docs: …`. Activa el hook una vez por clon: `git config core.hooksPath .githooks`.
3. La lógica nueva va en `UsipipoVpn.Core` con el test primero.
4. Antes de abrir la PR: `dotnet build UsipipoVpn.slnx -warnaserror` y `dotnet test` en verde.
5. **Nunca** subas un `.conf` real, claves, `*.pfx`, capturas con la IP de tu servidor ni binarios del motor. El `.gitignore` los excluye.

El trabajo en este repositorio es multiagente: el estado vivo está en `docs/HANDOFF.md` (interno, no versionado), las decisiones en `docs/PLAN.md` (interno, no versionado) y las reglas para agentes en [`AGENTS.md`](AGENTS.md).

## Licencia

Este repositorio **todavía no incluye un archivo de licencia**. Hasta que se añada, el código es de uso interno del proyecto: no lo redistribuyas ni lo comercialices sin hablar antes con el equipo.

Los componentes de WireGuard que se redistribuyen con el instalador conservan sus propias licencias: `tunnel.dll` y `wireguard-windows` (MIT) y WireGuardNT (`wireguard.dll`, licencia de binarios prefabricados: solo mediante su API pública y sin renombrar). Se incluyen en `engine\amd64\LICENSE-*.txt` al generar el motor.

## Créditos

Desarrollada por **usipipo-team** y **tasalo-team**.

- [WireGuard](https://www.wireguard.com/), [wireguard-windows](https://git.zx2c4.com/wireguard-windows/) y [WireGuardNT](https://www.wireguard.com/): el motor del túnel. «WireGuard» es una marca registrada de Jason A. Donenfeld.
- [AdGuard](https://adguard.com/), [OISD](https://oisd.nl/), [StevenBlack/hosts](https://github.com/StevenBlack/hosts), [Peter Lowe](https://pgl.yoyo.org/adservers/), [EasyList](https://easylist.to/), [uBlock Origin / uAssets](https://github.com/uBlockOrigin/uAssets), [URLhaus](https://urlhaus.abuse.ch/) (vía [malware-filter](https://gitlab.com/malware-filter/malware-filter)) y [DandelionSprout/adfilt](https://github.com/DandelionSprout/adfilt) (AntiMalware): listas de bloqueo.
- [Windows App SDK](https://learn.microsoft.com/windows/apps/windows-app-sdk/), [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) y [Inno Setup](https://jrsoftware.org/isinfo.php).
