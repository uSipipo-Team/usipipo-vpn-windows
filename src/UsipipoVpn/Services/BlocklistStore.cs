using UsipipoVpn.Core;

namespace UsipipoVpn.Services;

/// <summary>
/// Descarga las listas de bloqueo elegidas (con copia en caché en LocalFolder, renovada cada 3 días) y las une con las reglas propias
/// en un único <see cref="DomainFilter"/>. Nunca lanza: una lista que falla se omite (o se usa su caché) y queda anotado en Registros.
/// </summary>
public static class BlocklistStore
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(3);
    private const long MaxBytes = 40_000_000; // la mayor lista (AdGuard) pesa ~5 MB

    private static string Dir => Path.Combine(Windows.Storage.ApplicationData.Current.LocalFolder.Path, "blocklists");

    /// <param name="refresh">false = solo caché (sin red): al reabrir la app con el túnel activo el DNS aún no funciona.</param>
    public static async Task<DomainFilter> BuildAsync(IEnumerable<string> ids, string? ownRules, LogBuffer log, bool refresh = true, bool force = false)
    {
        var blocked = new HashSet<string>(StringComparer.Ordinal);
        var allowed = new HashSet<string>(StringComparer.Ordinal);

        foreach (var source in AdBlock.Sources.Where(s => ids.Contains(s.Id)))
        {
            var text = await LoadAsync(source, log, refresh, force);
            if (text is null) continue;
            var rules = await Task.Run(() => Blocklist.Parse(text));
            blocked.UnionWith(rules.Blocked);
            allowed.UnionWith(rules.Allowed);
            log.Info($"Lista «{source.Title}»: {rules.Blocked.Count:N0} dominios");
        }

        var own = Blocklist.Parse(ownRules);
        blocked.UnionWith(own.Blocked);
        allowed.UnionWith(own.Allowed);
        if (own.Blocked.Count + own.Allowed.Count > 0)
            log.Info($"Reglas propias: {own.Blocked.Count:N0} bloqueos, {own.Allowed.Count:N0} excepciones");

        return new DomainFilter(blocked, allowed);
    }

    private static async Task<string?> LoadAsync(AdBlockSource source, LogBuffer log, bool refresh, bool force)
    {
        var file = Path.Combine(Dir, source.Id + ".txt");
        var cached = File.Exists(file);
        var fresh = cached && DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < MaxAge;

        if (refresh && (force || !fresh))
        {
            try
            {
                Directory.CreateDirectory(Dir);
                using var response = await Http.GetAsync(source.Url, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > MaxBytes) throw new InvalidOperationException("lista demasiado grande");

                var tmp = file + ".tmp";
                await using (var input = await response.Content.ReadAsStreamAsync())
                await using (var output = File.Create(tmp))
                {
                    var buffer = new byte[81920];
                    long total = 0;
                    int n;
                    while ((n = await input.ReadAsync(buffer)) > 0)
                    {
                        total += n;
                        if (total > MaxBytes) throw new InvalidOperationException("lista demasiado grande");
                        await output.WriteAsync(buffer.AsMemory(0, n));
                    }
                }
                File.Move(tmp, file, overwrite: true);
                cached = true;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                log.Warn($"No se pudo descargar «{source.Title}»{(cached ? "; se usa la copia guardada" : "; se omite")}");
            }
        }

        try { return cached ? await File.ReadAllTextAsync(file) : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
}
