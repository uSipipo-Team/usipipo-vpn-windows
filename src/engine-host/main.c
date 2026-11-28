/* SPDX-License-Identifier: MIT
 * Anfitrion minimo del tunel de uSipipo VPN (sin el cliente oficial de WireGuard).
 *
 *   usipipo-engine.exe /service   <conf>     modo servicio: lo llama el SCM (README embeddable-dll-service)
 *   usipipo-engine.exe /install   <conf>     crea e inicia el servicio WireGuardTunnel$<nombre> (requiere admin)
 *   usipipo-engine.exe /uninstall <nombre>   detiene y borra el servicio y su .conf temporal (requiere admin)
 *
 * Servicio auxiliar (lo instala el instalador, una sola vez, con permisos de administrador):
 *   usipipo-engine.exe /installhelper <SID>  crea e inicia el servicio uSipipoVpnHelper (SYSTEM, arranque automatico)
 *   usipipo-engine.exe /uninstallhelper      detiene y borra uSipipoVpnHelper
 *   usipipo-engine.exe /helper <SID>         modo servicio: lo llama el SCM
 *
 * El auxiliar atiende una tuberia con nombre (\\.\pipe\usipipo-helper) solo a ese SID y a SYSTEM; rechaza clientes
 * remotos. Recibe "I <nombre>\n" (instalar) o "U <nombre>\n" (quitar) y responde el codigo de salida. Solo viaja el
 * nombre: la ruta del .conf la arma el propio servicio dentro de %ProgramData%\uSipipoVpn\run (misma validacion que
 * /install). Asi la app conecta y desconecta sin pedir UAC cada vez.
 *
 * Endurecimiento (este exe corre elevado): el .conf debe estar directamente en
 * %ProgramData%\uSipipoVpn\run\ y el nombre cumple la regla de WireGuard.
 * Nunca imprime ni registra el contenido del .conf. Codigos de salida: 0 ok, distintos de 0 error.
 */
#include <windows.h>
#include <sddl.h>
#include <string.h>
#include <wchar.h>

typedef BOOL (__cdecl *tunnel_proc_t)(LPCWSTR conf_file);

#define PREFIX L"WireGuardTunnel$"
#define HELPER_SVC L"uSipipoVpnHelper"
#define HELPER_PIPE L"\\\\.\\pipe\\usipipo-helper"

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

/* ---- Servicio auxiliar ------------------------------------------------------------------------------------- */

static wchar_t g_sid[96];
static SERVICE_STATUS_HANDLE g_ssh;
static SERVICE_STATUS g_st;

static BOOL valid_sid(const wchar_t *s)
{
	size_t n = lstrlenW(s);
	const wchar_t *c;
	PSID p;

	if (n < 8 || n > 80 || wcsncmp(s, L"S-1-", 4))
		return FALSE;
	for (c = s; *c; ++c)
		if (!((*c >= L'0' && *c <= L'9') || *c == L'-' || *c == L'S'))
			return FALSE;
	if (!ConvertStringSidToSidW(s, &p))
		return FALSE;
	LocalFree(p);
	return TRUE;
}

static void stop_wait(SC_HANDLE s)
{
	SERVICE_STATUS st;
	int i;

	ControlService(s, SERVICE_CONTROL_STOP, &st);
	for (i = 0; i < 50 && QueryServiceStatus(s, &st) && st.dwCurrentState != SERVICE_STOPPED; ++i)
		Sleep(200);
}

static int do_installhelper(const wchar_t *sid)
{
	wchar_t exe[MAX_PATH], cmd[2 * MAX_PATH + 128];
	SC_HANDLE scm, s;
	SERVICE_DESCRIPTIONW d;
	DWORD n;
	int rc = 0;

	if (!valid_sid(sid))
		return 14;
	n = GetModuleFileNameW(NULL, exe, MAX_PATH);
	if (!n || n >= MAX_PATH)
		return 13;
	_snwprintf(cmd, 2 * MAX_PATH + 128, L"\"%ls\" /helper %ls", exe, sid);

	scm = OpenSCManagerW(NULL, NULL, SC_MANAGER_CONNECT | SC_MANAGER_CREATE_SERVICE);
	if (!scm)
		return 20;
	s = OpenServiceW(scm, HELPER_SVC, SERVICE_ALL_ACCESS);
	if (s) {
		stop_wait(s);
		if (!ChangeServiceConfigW(s, SERVICE_NO_CHANGE, SERVICE_AUTO_START, SERVICE_NO_CHANGE, cmd, NULL, NULL,
					  NULL, NULL, NULL, NULL))
			rc = 22;
	} else {
		s = CreateServiceW(scm, HELPER_SVC, L"uSipipo VPN helper", SERVICE_ALL_ACCESS, SERVICE_WIN32_OWN_PROCESS,
				   SERVICE_AUTO_START, SERVICE_ERROR_NORMAL, cmd, NULL, NULL, NULL, NULL, NULL);
		if (!s)
			rc = GetLastError() == ERROR_SERVICE_MARKED_FOR_DELETE ? 24 : 22;
	}
	if (s && !rc) {
		d.lpDescription = L"Instala y quita el tunel de uSipipo VPN sin pedir permisos cada vez. Solo atiende al usuario que instalo la app.";
		ChangeServiceConfig2W(s, SERVICE_CONFIG_DESCRIPTION, &d);
		if (!StartServiceW(s, 0, NULL) && GetLastError() != ERROR_SERVICE_ALREADY_RUNNING)
			rc = 23;
	}
	if (s)
		CloseServiceHandle(s);
	CloseServiceHandle(scm);
	return rc;
}

static int do_uninstallhelper(void)
{
	SC_HANDLE scm, s;
	int rc = 0;

	scm = OpenSCManagerW(NULL, NULL, SC_MANAGER_CONNECT);
	if (!scm)
		return 20;
	s = OpenServiceW(scm, HELPER_SVC, SERVICE_STOP | SERVICE_QUERY_STATUS | DELETE);
	if (s) {
		stop_wait(s);
		if (!DeleteService(s) && GetLastError() != ERROR_SERVICE_MARKED_FOR_DELETE)
			rc = 24;
		CloseServiceHandle(s);
	} else if (GetLastError() != ERROR_SERVICE_DOES_NOT_EXIST) {
		rc = 22;
	}
	CloseServiceHandle(scm);
	return rc;
}

static void set_state(DWORD state)
{
	g_st.dwServiceType = SERVICE_WIN32_OWN_PROCESS;
	g_st.dwCurrentState = state;
	g_st.dwControlsAccepted = state == SERVICE_RUNNING ? (SERVICE_ACCEPT_STOP | SERVICE_ACCEPT_SHUTDOWN) : 0;
	SetServiceStatus(g_ssh, &g_st);
}

/* Atiende un cliente: lee una linea "I nombre" o "U nombre" (con tope de 5 s) y responde el codigo de salida. */
static void handle(HANDLE p)
{
	char buf[80], out[16];
	wchar_t name[40], dir[MAX_PATH], conf[MAX_PATH + 40];
	DWORD got = 0, n, avail;
	int i, rc = 2;

	for (i = 0; i < 50; ++i) {
		if (!PeekNamedPipe(p, NULL, 0, NULL, &avail, NULL))
			return;
		if (avail) {
			if (!ReadFile(p, buf + got, (DWORD)(sizeof buf - 1 - got), &n, NULL))
				return;
			got += n;
			if (memchr(buf, '\n', got) || got >= sizeof buf - 1)
				break;
		} else {
			Sleep(100);
		}
	}
	buf[got] = 0;
	if (got >= 3 && buf[1] == ' ' && (buf[0] == 'I' || buf[0] == 'U')) {
		const char *e = buf + 2;
		size_t k = 0;

		while (*e && *e != '\n' && *e != '\r' && k < 33 && (unsigned char)*e < 0x80)
			name[k++] = (wchar_t)*e++;
		name[k] = 0;
		if ((*e && *e != '\n' && *e != '\r') || !valid_name(name))
			rc = 12;
		else if (buf[0] == 'U')
			rc = do_uninstall(name);
		else if (run_dir(dir))
			rc = 10;
		else {
			_snwprintf(conf, MAX_PATH + 40, L"%ls%ls.conf", dir, name);
			rc = do_install(conf);
		}
	}
	n = (DWORD)wsprintfA(out, "%d\n", rc);
	WriteFile(p, out, n, &n, NULL);
	FlushFileBuffers(p);
}

static void serve(void)
{
	wchar_t sddl[200];
	PSECURITY_DESCRIPTOR sd;
	SECURITY_ATTRIBUTES sa = { sizeof sa, NULL, FALSE };

	/* Solo SYSTEM y el usuario que instalo la app. */
	_snwprintf(sddl, 200, L"D:P(A;;GA;;;SY)(A;;GRGW;;;%ls)", g_sid);
	if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(sddl, SDDL_REVISION_1, &sd, NULL))
		return;
	sa.lpSecurityDescriptor = sd;
	for (;;) {
		HANDLE p = CreateNamedPipeW(HELPER_PIPE, PIPE_ACCESS_DUPLEX | FILE_FLAG_FIRST_PIPE_INSTANCE,
					    PIPE_TYPE_BYTE | PIPE_READMODE_BYTE | PIPE_WAIT | PIPE_REJECT_REMOTE_CLIENTS, 1,
					    64, 64, 0, &sa);
		if (p == INVALID_HANDLE_VALUE) {
			Sleep(1000);
			continue;
		}
		if (ConnectNamedPipe(p, NULL) || GetLastError() == ERROR_PIPE_CONNECTED)
			handle(p);
		DisconnectNamedPipe(p);
		CloseHandle(p);
	}
}

static void WINAPI ctrl(DWORD code)
{
	if (code == SERVICE_CONTROL_STOP || code == SERVICE_CONTROL_SHUTDOWN) {
		set_state(SERVICE_STOPPED);
		ExitProcess(0);
	}
}

static void WINAPI svc_main(DWORD argc, LPWSTR *argv)
{
	(void)argc;
	(void)argv;
	g_ssh = RegisterServiceCtrlHandlerW(HELPER_SVC, ctrl);
	if (!g_ssh)
		return;
	set_state(SERVICE_RUNNING);
	serve();
	set_state(SERVICE_STOPPED);
}

static int do_helper(const wchar_t *sid)
{
	SERVICE_TABLE_ENTRYW table[] = { { (LPWSTR)HELPER_SVC, svc_main }, { NULL, NULL } };

	if (!valid_sid(sid))
		return 14;
	lstrcpynW(g_sid, sid, 96);
	return StartServiceCtrlDispatcherW(table) ? 0 : 1;
}

int wmain(int argc, wchar_t **argv)
{
	if (argc == 2 && !lstrcmpW(argv[1], L"/uninstallhelper"))
		return do_uninstallhelper();
	if (argc != 3)
		return 2;
	if (!lstrcmpW(argv[1], L"/service"))
		return do_service(argv[2]);
	if (!lstrcmpW(argv[1], L"/install"))
		return do_install(argv[2]);
	if (!lstrcmpW(argv[1], L"/uninstall"))
		return do_uninstall(argv[2]);
	if (!lstrcmpW(argv[1], L"/installhelper"))
		return do_installhelper(argv[2]);
	if (!lstrcmpW(argv[1], L"/helper"))
		return do_helper(argv[2]);
	return 2;
}
