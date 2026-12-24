using System.Security.Cryptography;
using System.Text;

namespace MediaHubly;

internal sealed class CoverStore(string directory, HttpClient client)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(7);
    private const int LargestFile = 6 * 1024 * 1024;
    private const int FolderBudget = 128 * 1024 * 1024;
    private int writes;

    public async Task<byte[]> ReadAsync(string url, CancellationToken token)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https")
            throw new InvalidDataException("Endereço da capa inválido.");
        var name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url))) + ".cover";
        var path = Path.Combine(directory, name);
        try
        {
            var file = new FileInfo(path);
            if (file.Exists && file.Length is > 0 and <= LargestFile && DateTime.UtcNow - file.LastWriteTimeUtc < Lifetime)
                return await File.ReadAllBytesAsync(path, token);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }

        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(LargestFile, token);
        var bytes = await response.Content.ReadAsByteArrayAsync(token);
        if (bytes.Length == 0) throw new InvalidDataException("Capa vazia.");
        try
        {
            Directory.CreateDirectory(directory);
            string temp = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                await File.WriteAllBytesAsync(temp, bytes, token);
                File.Move(temp, path, true);
            }
            finally { File.Delete(temp); }
            if ((Interlocked.Increment(ref writes) - 1) % 16 == 0) Trim();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return bytes;
    }

    private void Trim()
    {
        long total = 0;
        foreach (var file in new DirectoryInfo(directory).EnumerateFiles("*.cover").OrderByDescending(f => f.LastWriteTimeUtc))
        {
            total += file.Length;
            if (total > FolderBudget || DateTime.UtcNow - file.LastWriteTimeUtc >= Lifetime) file.Delete();
        }
    }
}
