# Seguridad

## Reportar una vulnerabilidad
No abras un issue público. Usa *Security → Report a vulnerability* del repositorio (aviso privado de GitHub).

## Reglas del proyecto
- **Nunca** se versionan configuraciones `.conf` de WireGuard, claves privadas, `*.pfx`/`*.key` ni `.env` (ver `.gitignore`). Los tests usan solo claves de ejemplo falsas en `tests/fixtures`.
- Las claves privadas del túnel se guardan cifradas con DPAPI (usuario actual), nunca en texto plano ni en logs. Los logs enmascaran `PrivateKey` y `PresharedKey`.
- Dependencias fijadas (`packages.lock.json`, restauración bloqueada en CI) y auditadas (`NuGetAudit`, Dependabot).
- Las versiones salen de etiquetas `vX.Y.Z`; los releases se firman en CI con secretos del repositorio, nunca desde un equipo local.
