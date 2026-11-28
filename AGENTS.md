# AGENTS.md — uSipipo VPN para Windows (taso-wgwin)

Trabajo **multiagente**: cualquier agente puede continuar cuando otro se quede sin créditos.

## Al empezar
1. Lee `docs/HANDOFF.md` (local, no versionado: te lo pasa quien tenga el proyecto) (estado, siguiente paso exacto) y `docs/PLAN.md` (decisiones y fases).
2. Si tienes `claude-mem`: `mem-search` de «usipipo vpn windows» para recuperar contexto.
3. `git config core.hooksPath .githooks` (una vez por clon) y `dotnet test` para confirmar que todo está verde.

## Al terminar (o antes de quedarte sin créditos)
Actualiza `docs/HANDOFF.md` (local, no se commitea): qué hiciste, qué falló y por qué, siguiente paso concreto. Commit convencional.

## Reglas
- **Ponytail + karpathy-guidelines**: el cambio mínimo y completo; cambios quirúrgicos; criterio de éxito verificable. Atajos con límite conocido: comentario `shortcut: <límite>, <cuándo ampliar>`.
- **TDD** en `UsipipoVpn.Core` (sin UI): test primero, luego código. Asserts nativos de xUnit (FluentAssertions v8+ es de pago).
- Commits **Conventional Commits** (`feat(rutas): …`); el hook lo exige y de ahí sale la versión. Nunca edites versiones a mano.
- **Subida a GitHub**: la hace el usuario/compañero (el repo se deja preparado, sin remoto). Nada de secretos: ni `.conf` de WireGuard reales, ni claves, ni `.pfx`.
- Plataformas **x64/ARM64**, nunca AnyCPU. App **empaquetada** por defecto; actívala con `winapp run`, no ejecutando el .exe.
- Dependencias fijadas (sin `Version="*"`); `packages.lock.json` se versiona.
- Acerca de: «Desarrollada por usipipo-team y tasalo-team».
- Windows/PowerShell: encadena con `;`, no `&&`. Lectura del repo Android usipipo-vpn por `ssh mow` es **solo lectura**.

## Herramientas WinUI (configurarlas si no las tienes)
- **WinApp CLI** ≥ 0.7: `winget install Microsoft.winappcli --source winget` (`winapp --help`).
  Útiles: `winapp run`, `winapp find-ui "<consulta>"`, `winapp find-api`, `winapp ui inspect|invoke|screenshot`, `winapp package|sign|cert`.
- **Plugin WinUI** (skills `winui-design`, `winui-dev-workflow`, `winui-ui-testing`, `winui-packaging`, `winui-code-review`):
  - GitHub Copilot CLI: `copilot plugin marketplace add microsoft/WinAppCli` y `copilot plugin install winui@winappcli`.
  - Claude Code / Codex: sigue las instrucciones de https://github.com/microsoft/WinAppCli#-using-with-ai-coding-agents
- Requisitos: Windows 11, .NET SDK 10 (`global.json`), Windows App SDK, **Developer Mode activado**.
- Ejecutar: `winapp run src/UsipipoVpn --detach --json`. Tests: `dotnet test tests/UsipipoVpn.Core.Tests`.
