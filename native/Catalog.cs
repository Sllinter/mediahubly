using System.Text.Json.Nodes;
using static MediaHubly.Backend;

namespace MediaHubly;

internal record SearchItem(string Id, string Title, string? Cover, string? Year, string? Author = null, int? Pages = null);
internal static class Catalog
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(25) };
    private static async Task<JsonNode?> Fetch(string url)
    {
        using var res = await Http.GetAsync(url);
        res.EnsureSuccessStatusCode();
        return JsonNode.Parse(await res.Content.ReadAsStringAsync());
    }

    public static async Task<List<SearchItem>> Trending(MediaKind kind)
    {
        if (kind.Type is not ("movie" or "series")) return [];
        var results = await Fetch($"https://v3-cinemeta.strem.io/catalog/{kind.Type}/top.json");
        return Rows(results?["metas"]).Take(12).Select(movie => new SearchItem(
            Text(movie, "id"), Text(movie, "name"), Text(movie, "poster"), Text(movie, "releaseInfo"))).ToList();
    }

    public static async Task<List<SearchItem>> Search(MediaKind kind, string query)
    {
        string q = Encode(query.Trim());
        switch (kind.Type)
        {
            case "movie":
                var key = Preferences.Default.Get("tmdb.key", "");
                if (string.IsNullOrWhiteSpace(key))
                {
                    var results = await Fetch($"https://v3-cinemeta.strem.io/catalog/movie/top/search={q}.json");
                    return Rows(results?["metas"]).Select(m => new SearchItem(Text(m, "id"), Text(m, "name"), Text(m, "poster"), Text(m, "releaseInfo"))).ToList();
                }
                var films = await Fetch($"https://api.themoviedb.org/3/search/movie?api_key={Encode(key)}&language=pt-BR&query={q}");
                return Rows(films?["results"]).Select(m => new SearchItem(Text(m, "id"), Text(m, "title"), m["poster_path"] is null ? null : "https://image.tmdb.org/t/p/w500" + m["poster_path"], Text(m, "release_date").Split('-')[0])).ToList();
            case "series":
                var series = await Fetch($"https://api.tvmaze.com/search/shows?q={q}");
                return Rows(series).Select(m => m["show"]!.AsObject()).Select(m => new SearchItem(Text(m, "id"), Text(m, "name"), m["image"]?["original"]?.ToString(), Text(m, "premiered").Split('-')[0])).ToList();
            case "book":
                var books = await Fetch($"https://openlibrary.org/search.json?q={q}&limit=24&fields=key,title,author_name,cover_i,first_publish_year,number_of_pages_median");
                return Rows(books?["docs"]).Select(m => new SearchItem(Text(m, "key"), Text(m, "title"), m["cover_i"] is null ? null : $"https://covers.openlibrary.org/b/id/{m["cover_i"]}-L.jpg", Text(m, "first_publish_year"), (m["author_name"] as JsonArray)?.FirstOrDefault()?.ToString(), m["number_of_pages_median"]?.GetValue<int>())).ToList();
            default:
                var games = await Fetch($"https://store.steampowered.com/api/storesearch/?term={q}&l=portuguese&cc=BR");
                return Rows(games?["items"]).Select(m => new SearchItem(Text(m, "id"), Text(m, "name"), $"https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/{m["id"]}/library_600x900.jpg", null)).ToList();
        }
    }
}
