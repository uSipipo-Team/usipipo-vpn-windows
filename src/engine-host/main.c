/* SPDX-License-Identifier: MIT
 * Anfitrion minimo del tunel de uSipipo VPN (sin el cliente oficial de WireGuard).
 *
 *   usipipo-engine.exe /service   <conf>     modo servicio: lo llama el SCM (README embeddable-dll-service)
 *   usipipo-engine.exe /install   <conf>     crea e inicia el servicio WireGuardTunnel$<nombre> (requiere admin)
 *   usipipo-engine.exe /uninstall <nombre>   detiene y borra el servicio y su .conf temporal (requiere admin)
 *
 * Endurecimiento (este exe corre elevado): el .conf debe estar directamente en
 * %ProgramData%\uSipipoVpn\run\ y el nombre cumple la regla de WireGuard.
 * Nunca imprime ni registra el contenido del .conf. Codigos de salida: 0 ok, distintos de 0 error.
 */
#include <windows.h>
#include <wchar.h>

typedef BOOL (__cdecl *tunnel_proc_t)(LPCWSTR conf_file);

#define PREFIX L"WireGuardTunnel$"

static BOOL valid_name(const wchar_t *s)
{
	size_t n = lstrlenW(s);
	if (!n || n > 32)
		return FALSE;
	for (; *s; ++s) {
		wchar_t c = *s;
		if (!((c >= L'A' && c <= L'Z') || (c >= L'a' && c <= L'z') || (c >= L'0' && c <= L'9') ||
		      c == L'_' || c == L'=' || c == L'+' || c == L'.' || c == L'-'))
			return FALSE;
	}
	return TRUE;
}

static int run_dir(wchar_t *out)
{
	DWORD n = ExpandEnvironmentStringsW(L"%ProgramData%\\uSipipoVpn\\run\\", out, MAX_PATH);
	return (n && n <= MAX_PATH) ? 0 : 10;
}

/* Valida conf y extrae el nombre del tunel (base sin ".conf"). */
static int parse_conf(const wchar_t *conf, wchar_t *name)
{
	wchar_t dir[MAX_PATH];
	size_t dl, cl, bl;
	const wchar_t *base;

	if (run_dir(dir))
		return 10;
	dl = lstrlenW(dir);
	cl = lstrlenW(conf);
	if (cl >= MAX_PATH || cl <= dl + 5)
		return 11;
	if (CompareStringOrdinal(conf, (int)dl, dir, (int)dl, TRUE) != CSTR_EQUAL)
		return 11;
	base = conf + dl;
	if (wcschr(base, L'\\') || wcschr(base, L'/') || wcschr(base, L'"'))
		return 11;
	bl = lstrlenW(base);
	if (lstrcmpiW(base + bl - 5, L".conf"))
		return 11;
	if (bl - 5 > 32)
		return 12;
	wmemcpy(name, base, bl - 5);
	name[bl - 5] = 0;
	return valid_name(name) ? 0 : 12;
}

static int do_install(const wchar_t *conf)
{
	wchar_t name[40], svc[64], disp[96], exe[MAX_PATH], cmd[2 * MAX_PATH + 32];
	SC_HANDLE scm, s;
	SERVICE_SID_INFO sid = { SERVICE_SID_TYPE_UNRESTRICTED };
	DWORD n;
	int rc = parse_conf(conf, name);

	if (rc)
		return rc;
	n = GetModuleFileNameW(NULL, exe, MAX_PATH);
	if (!n || n >= MAX_PATH)
		return 13;
	_snwprintf(svc, 64, PREFIX L"%ls", name);
	_snwprintf(disp, 96, L"uSipipo VPN tunnel: %ls", name);
	_snwprintf(cmd, 2 * MAX_PATH + 32, L"\"%ls\" /service \"%ls\"", exe, conf);

	scm = OpenSCManagerW(NULL, NULL, SC_MANAGER_CONNECT | SC_MANAGER_CREATE_SERVICE);
	if (!scm)
		return 20;
	s = CreateServiceW(scm, svc, disp, SERVICE_ALL_ACCESS, SERVICE_WIN32_OWN_PROCESS, SERVICE_DEMAND_START,
			   SERVICE_ERROR_NORMAL, cmd, NULL, NULL, L"Nsi\0TcpIp\0", NULL, NULL);
	if (!s) {
		CloseServiceHandle(scm);
		return GetLastError() == ERROR_SERVICE_EXISTS ? 21 : 22;
	}
	/* Imprescindible segun el README oficial. */
	if (!ChangeServiceConfig2W(s, SERVICE_CONFIG_SERVICE_SID_INFO, &sid) || !StartServiceW(s, 0, NULL)) {
		DeleteService(s);
		DeleteFileW(conf);
		CloseServiceHandle(s);
		CloseServiceHandle(scm);
		return 23;
	}
	CloseServiceHandle(s);
	CloseServiceHandle(scm);
	return 0;
}

static int do_uninstall(const wchar_t *name)
{
	wchar_t svc[64], conf[MAX_PATH + 40], dir[MAX_PATH];
	SC_HANDLE scm, s;
	SERVICE_STATUS st;
	int i, rc = 0;

	if (!valid_name(name) || run_dir(dir))
		return 12;
	_snwprintf(svc, 64, PREFIX L"%ls", name);
	scm = OpenSCManagerW(NULL, NULL, SC_MANAGER_CONNECT);
	if (!scm)
		return 20;
	s = OpenServiceW(scm, svc, SERVICE_STOP | SERVICE_QUERY_STATUS | DELETE);
	if (s) {
		ControlService(s, SERVICE_CONTROL_STOP, &st);
		for (i = 0; i < 50 && QueryServiceStatus(s, &st) && st.dwCurrentState != SERVICE_STOPPED; ++i)
			Sleep(200);
		if (!DeleteService(s) && GetLastError() != ERROR_SERVICE_MARKED_FOR_DELETE)
			rc = 24;
		CloseServiceHandle(s);
	} else if (GetLastError() != ERROR_SERVICE_DOES_NOT_EXIST) {
		rc = 22;
	}
	CloseServiceHandle(scm);
	/* El .conf temporal lleva la clave privada: se borra siempre. */
	_snwprintf(conf, MAX_PATH + 40, L"%ls%ls.conf", dir, name);
	DeleteFileW(conf);
	return rc;
}

static int do_service(const wchar_t *conf)
{
	wchar_t dll[MAX_PATH];
	DWORD n = GetModuleFileNameW(NULL, dll, MAX_PATH);
	HMODULE lib;
	tunnel_proc_t proc;

	if (!n || n >= MAX_PATH)
		return 3;
	while (n && dll[n - 1] != L'\\')
		--n;
	if (n + 11 >= MAX_PATH)
		return 3;
	lstrcpyW(dll + n, L"tunnel.dll");
	lib = LoadLibraryExW(dll, NULL, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
	if (!lib)
		return 4;
	proc = (tunnel_proc_t)GetProcAddress(lib, "WireGuardTunnelService");
	if (!proc)
		return 5;
	return proc(conf) ? 0 : 1;
}

int wmain(int argc, wchar_t **argv)
{
	if (argc != 3)
		return 2;
	if (!lstrcmpW(argv[1], L"/service"))
		return do_service(argv[2]);
	if (!lstrcmpW(argv[1], L"/install"))
		return do_install(argv[2]);
	if (!lstrcmpW(argv[1], L"/uninstall"))
		return do_uninstall(argv[2]);
	return 2;
}
