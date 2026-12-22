using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MediaHubly;

internal sealed class Backend
{
    internal const string Url = "https://wrqymmhfrezrkmtqxxmr.supabase.co";
    internal const string PublicKey = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6IndycXltbWhmcmV6cmttdHF4eG1yIiwicm9sZSI6ImFub24iLCJpYXQiOjE3NDg4MzE2NzUsImV4cCI6MjA2NDQwNzY3NX0.kr97YbyMIhEKerse5vvi0koA2_h3kszyEp1I2r2mGhY";
    private readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private readonly SemaphoreSlim renew = new(1);
    private JsonObject? session;
    public string? UserId => session?["user"]?["id"]?.GetValue<string>();
    public string Email => session?["user"]?["email"]?.GetValue<string>() ?? "";
    public static string Encode(string value) => Uri.EscapeDataString(value);
    public static string Text(JsonNode? j, string key, string fallback = "") => j?[key]?.ToString() ?? fallback;
    public static double Number(JsonNode? j, string key) => double.TryParse(Text(j, key), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : 0;
    public static List<JsonObject> Rows(JsonNode? j) => j is JsonArray a ? a.OfType<JsonObject>().ToList() : [];
    public async Task<bool> Restore()
    {
        try
        {
            var encoded = await SecureStorage.Default.GetAsync("mediahubly.session");
            if (encoded is null) return false;
            session = JsonNode.Parse(encoded) as JsonObject;
            await Ensure();
            return UserId is not null;
        }
        catch { session = null; return false; }
    }
    private async Task Save(JsonObject next)
    {
        if (next["access_token"] is null) throw new InvalidOperationException("Sessão não disponível.");
        session = next;
        if (next["expires_at"] is null)
            next["expires_at"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + (long)Number(next, "expires_in");
        try { await SecureStorage.Default.SetAsync("mediahubly.session", next.ToJsonString()); }
        catch { /* Session stays in memory if OS credential storage is unavailable. */ }
    }
    public async Task Login(string email, string password) =>
        await Save((await Request(HttpMethod.Post, "/auth/v1/token?grant_type=password", new { email, password }, false))!.AsObject());
    public async Task<bool> Register(string email, string password, string name)
    {
        var result = (await Request(HttpMethod.Post, "/auth/v1/signup", new { email, password, data = new { name } }, false))!.AsObject();
        if (result["access_token"] is null) return false;
        await Save(result);
        return true;
    }
    public async Task Recover(string email) => await Request(HttpMethod.Post, "/auth/v1/recover?redirect_to=" + Encode("https://mediahubly.com/"), new { email }, false);
    public async Task Logout()
    {
        try { if (session is not null) await Request(HttpMethod.Post, "/auth/v1/logout", null, true); }
        catch { }
        session = null;
        SecureStorage.Default.Remove("mediahubly.session");
    }
    private async Task Ensure()
    {
        if (session is null) throw new InvalidOperationException("Entre na sua conta.");
        if (Number(session, "expires_at") > DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 60) return;
        await renew.WaitAsync();
        try
        {
            if (Number(session, "expires_at") > DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 60) return;
            var token = Text(session, "refresh_token");
            await Save((await Request(HttpMethod.Post, "/auth/v1/token?grant_type=refresh_token", new { refresh_token = token }, false))!.AsObject());
        }
        finally { renew.Release(); }
    }
    private async Task<JsonNode?> Request(HttpMethod method, string path, object? body = null, bool authenticated = true, string? prefer = null)
    {
        if (authenticated) await Ensure();
        using var req = new HttpRequestMessage(method, Url + path);
        req.Headers.Add("apikey", PublicKey);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", authenticated ? Text(session, "access_token") : PublicKey);
        if (prefer != null) req.Headers.Add("Prefer", prefer);
        if (body != null) req.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        using var res = await http.SendAsync(req);
        string content = await res.Content.ReadAsStringAsync();
        JsonNode? parsed = null;
        if (!string.IsNullOrWhiteSpace(content))
        {
            try { parsed = JsonNode.Parse(content); } catch (JsonException) { }
        }
        if (!res.IsSuccessStatusCode)
            throw new HttpRequestException(Text(parsed, "message", Text(parsed, "msg", Text(parsed, "error_description", $"Erro {(int)res.StatusCode}"))));
        return parsed;
    }
    public async Task<List<JsonObject>> Select(string table, string query = "select=*") =>
        Rows(await Request(HttpMethod.Get, "/rest/v1/" + table + "?" + query));
    public async Task<List<JsonObject>> All(string table, string query)
    {
        List<JsonObject> result = [];
        for (int offset = 0; ; offset += 500)
        {
            var batch = await Select(table, query + $"&limit=500&offset={offset}");
            result.AddRange(batch);
            if (batch.Count < 500) return result;
        }
    }
    public async Task<List<JsonObject>> Activities(int offset) =>
        Rows(await Request(HttpMethod.Post, "/rest/v1/rpc/get_following_activities", new { p_follower_id = UserId, p_limit = 15, p_offset = offset }));
    public async Task Insert(string table, object row) =>
        await Request(HttpMethod.Post, "/rest/v1/" + table, row, true, "return=minimal");
    public async Task Upsert(string table, object row) =>
        await Request(HttpMethod.Post, "/rest/v1/" + table, row, true, "resolution=merge-duplicates,return=minimal");
    public async Task Update(string table, string filter, object row) =>
        await Request(HttpMethod.Patch, "/rest/v1/" + table + "?" + filter, row, true, "return=minimal");
    public async Task Delete(string table, string filter) =>
        await Request(HttpMethod.Delete, "/rest/v1/" + table + "?" + filter, null, true, "return=minimal");
    public string Own => "user_id=eq." + Encode(UserId ?? throw new InvalidOperationException("Sessão não disponível."));
    public async Task<List<JsonObject>> Library(MediaKind kind) => await All(kind.Table, "select=*&" + Own + "&order=added_at.desc,id.asc");
}

internal record MediaKind(string Label, string Icon, string Table, string Type, string CoverField, string[] Statuses)
{
    public static readonly MediaKind[] All =
    [
        new("Filmes", "\ue0d0", "user_movies", "movie", "poster_url", ["Wishlist", "Finalizado", "Pausado", "Abandonado"]),
        new("Séries", "\ue195", "user_series", "series", "poster_url", ["Wishlist", "Assistindo", "Finalizado", "Pausado", "Abandonado"]),
        new("Livros", "\ue05f", "user_books", "book", "cover_url", ["Wishlist", "Lendo", "Finalizado", "Pausado", "Abandonado"]),
        new("Jogos", "\ue0df", "user_games", "game", "game_cover_url", ["Wishlist", "Jogando", "Finalizado", "Pausado", "Abandonado", "Platinado"])
    ];
    public static string Title(JsonObject item) => Backend.Text(item, "title", Backend.Text(item, "game_name", "Sem título"));
    public static string Cover(JsonObject item) => Backend.Text(item, "poster_url", Backend.Text(item, "cover_url", Backend.Text(item, "game_cover_url")));
    public static bool Done(JsonObject item) => new[] { "Assistido", "Finalizado", "Zerado", "Platinado", "Platinum", "Lido", "Completed" }.Contains(Backend.Text(item, "status"));
    public static bool Active(JsonObject item) => new[] { "Assistindo", "Lendo", "Jogando", "Playing", "Reading", "Watching" }.Contains(Backend.Text(item, "status"));
}
