using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace MediaHubly;

internal record AvailableUpdate(string Version, string Notes, string Name, string Url, string Digest, long Size);

internal static class Updates
{
#if WINDOWS
    // Unpackaged WinUI can retain a previous manifest version in AppInfo after an incremental build.
    public static string Installed { get; } = typeof(Updates).Assembly.GetName().Version!.ToString(3);
#else
    public static string Installed => AppInfo.Current.Version.ToString(3);
#endif
    private const string Repository = "Sllinter/mediahubly";
#if ANDROID
    public const string AssetName = "MediaHubly-Android.apk";
#else
    public const string AssetName = "MediaHubly-Windows-x64-Setup.exe";
#endif
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };
    public static async Task<AvailableUpdate?> Check()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/" + Repository + "/releases/latest");
        request.Headers.UserAgent.ParseAdd("MediaHubly/" + Installed);
        using var response = await Http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var release = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
        string tag = Backend.Text(release, "tag_name");
        if (!Version.TryParse(tag.TrimStart('v'), out var latest) || !Version.TryParse(Installed, out var current) || latest <= current) return null;
        var asset = Backend.Rows(release["assets"]).FirstOrDefault(a => Backend.Text(a, "name") == AssetName);
        if (asset is null) return null;
        string url = Backend.Text(asset, "browser_download_url");
        if (url != $"https://github.com/{Repository}/releases/download/{tag}/{AssetName}") throw new InvalidOperationException("Endereço da atualização inválido.");
        string digest = Backend.Text(asset, "digest");
        if (!digest.StartsWith("sha256:") || digest.Length != 71) throw new InvalidOperationException("Integridade da versão ainda indisponível.");
        return new(latest.ToString(), Backend.Text(release, "body"), AssetName, url, digest[7..], (long)Backend.Number(asset, "size"));
    }
    public static async Task<string> Download(AvailableUpdate update, IProgress<double> progress)
    {
        string folder = Path.Combine(FileSystem.CacheDirectory, "updates");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, update.Name);
        string partial = file + ".part";
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, update.Url);
            request.Headers.UserAgent.ParseAdd("MediaHubly/" + Installed);
            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            await using (var input = await response.Content.ReadAsStreamAsync())
            await using (var output = File.Create(partial))
            {
                long total = 0;
                byte[] buffer = new byte[128 * 1024];
                int count;
                while ((count = await input.ReadAsync(buffer)) > 0)
                {
                    total += count;
                    if (total > update.Size) throw new InvalidDataException("Tamanho inesperado.");
                    await output.WriteAsync(buffer.AsMemory(0, count));
                    progress.Report((double)total / update.Size);
                }
                if (total != update.Size) throw new InvalidDataException("Download incompleto.");
            }
            await using (var stream = File.OpenRead(partial))
            {
                string actual = Convert.ToHexString(await SHA256.HashDataAsync(stream));
                if (!actual.Equals(update.Digest, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("A integridade do download não foi confirmada.");
            }
            File.Move(partial, file, true);
            return file;
        }
        finally { if (File.Exists(partial)) File.Delete(partial); }
    }
    public static Task Install(string file)
    {
#if ANDROID
        MainActivity.InstallUpdate(file);
#elif WINDOWS
        var start = new System.Diagnostics.ProcessStartInfo(file) { UseShellExecute = true, Arguments = "/S" };
        System.Diagnostics.Process.Start(start);
        Application.Current?.Quit();
#endif
        return Task.CompletedTask;
    }
}
