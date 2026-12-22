using System.Text.Json.Nodes;
using static MediaHubly.Backend;

namespace MediaHubly;

internal partial class HubPage
{
    private MediaKind? exploring;
    private bool searchingPeople;
    private Task Users()
    {
        searchingPeople = true;
        return Navigate(1);
    }
    private void Discover()
    {
        var heading = Center(Heading("DESCUBRA NOVAS", wide ? 62 : 30));
        var accent = Center(Heading("MÍDIAS & PESSOAS", wide ? 62 : 30, Cyan));
        var intro = Stack(Center(Text("✦   EXPLORE O UNIVERSO", 11, Cyan, true)), heading, accent,
            Center(Text("Explore jogos, filmes, séries, livros e encontre outros exploradores para expandir sua galáxia.", wide ? 18 : 14, Muted)));
        intro.Spacing = 6;
        intro.Padding = new Thickness(0, wide ? 35 : 5, 0, 12);
        body.Add(intro);
        var tabs = Columns(2, [Tab("Explorar Mídia", "", !searchingPeople, () => Go(1)), Tab("Encontrar Usuários", "", searchingPeople, Users)], 4);
        tabs.WidthRequest = Math.Min(410, PageWidth - 40);
        body.Add(Center(Panel(tabs, 3)));
        if (searchingPeople) { FindPeople(); return; }
        if (exploring == null) body.Add(Center(Heading("Selecione um tipo de mídia para começar", wide ? 25 : 18)));
        else body.Add(Link("←   Voltar à Seleção", () => Go(1)));
        var choices = Columns(PageWidth > 700 ? 4 : 2, Categories.Select(media =>
        {
            var tile = Button(media.Label.ToUpperInvariant(), () => { exploring = media; return Navigate(1); });
            tile.BackgroundColor = media == exploring ? Color.FromArgb("#092631") : Surface;
            tile.BorderColor = media == exploring ? Cyan : Line;
            tile.BorderWidth = 1;
            tile.CornerRadius = 16;
            tile.ImageSource = new FontImageSource { FontFamily = "Lucide", Glyph = media.Icon, Size = exploring == null ? 36 : 18, Color = CategoryColor(media) };
            tile.HeightRequest = exploring == null ? 130 : 54;
            if (exploring == null) tile.ContentLayout = new Microsoft.Maui.Controls.Button.ButtonContentLayout(Microsoft.Maui.Controls.Button.ButtonContentLayout.ImagePosition.Top, 16);
            return tile;
        }));
        choices.WidthRequest = Math.Min(890, PageWidth - (wide ? 90 : 36));
        body.Add(Center(choices));
        if (exploring is not MediaKind media) return;
        var query = Field("Pesquisar em " + media.Label.ToLowerInvariant() + "...");
        var results = Stack();
        int generation = 0;
        async Task ShowTrending()
        {
            int request = ++generation;
            results.Clear();
            if (media.Type is not ("movie" or "series")) return;
            try
            {
                var picks = await Catalog.Trending(media);
                if (request != generation || exploring != media) return;
                var existing = await api.Library(media);
                if (request != generation || exploring != media) return;
                results.Add(Row(Icon("\ue191"), Heading("Trending Now", 24)));
                results.Add(Columns(wide ? 4 : 2, picks.Select(i => SearchCard(media, i, existing)), 16));
            }
            catch (HttpRequestException) { /* Search stays available when rankings are offline. */ }
            catch (TaskCanceledException) { }
            catch (System.Text.Json.JsonException) { }
        }
        var find = Button("Buscar", async () =>
        {
            if (Optional(query.Text) == null) return;
            int request = ++generation;
            results.Clear();
            results.Add(Center(Text("Buscando no universo...", 14, Muted)));
            try
            {
                var matches = await Catalog.Search(media, query.Text);
                var existing = await api.Library(media);
                if (request != generation) return;
                results.Clear();
                if (matches.Count == 0) results.Add(Center(Text("Nenhum resultado encontrado", 15, Muted)));
                else results.Add(Cards(matches.Select(i => SearchCard(media, i, existing))));
            }
            catch { if (request != generation) return; results.Clear(); results.Add(Text("Falha ao buscar resultados. Verifique sua conexão ou tente novamente mais tarde.", 14, Coral)); }
        }, true);
        query.Completed += (_, _) => ((IButtonController)find).SendClicked();
        var clear = IconAction("\ue1b2", "Limpar busca", async () => { query.Text = ""; await ShowTrending(); });
        body.Add(Pair(SearchBox(query, action: clear), find));
        body.Add(results);
        _ = ShowTrending();
        var title = Field("Título");
        var cover = Field("URL da capa (opcional)");
        var manual = Stack(title, cover, Button("Continuar", () =>
        {
            if (Optional(title.Text) is not string name) throw new Exception("Informe o título.");
            AddResult(media, new("manual-" + Guid.NewGuid(), name, cover.Text, null));
            return Task.CompletedTask;
        }));
        manual.IsVisible = false;
        body.Add(Panel(Stack(Link("+ Cadastro manual", () => { manual.IsVisible = !manual.IsVisible; return Task.CompletedTask; }, Cyan), manual)));
    }
    private View SearchCard(MediaKind media, SearchItem result, List<JsonObject> existing)
    {
        var saved = existing.FirstOrDefault(i => MediaKind.Title(i).Equals(result.Title, StringComparison.OrdinalIgnoreCase) && (string.IsNullOrEmpty(result.Year) || Value(i, "year", result.Year) == result.Year));
        Task Open()
        {
            if (saved != null) Details(new(media, saved)); else AddResult(media, result);
            return Task.CompletedTask;
        }
        var info = Stack(Heading(result.Title, 15), OneLine(result.Author ?? result.Year ?? "", 12, Muted), Button(saved == null ? "+ Adicionar" : "Na Biblioteca", Open, saved == null));
        info.Padding = 10;
        return Panel(Stack(Tap(Picture(result.Cover, wide ? 280 : 200), Open), info), 0);
    }
    private void AddResult(MediaKind media, SearchItem item)
    {
        var row = new JsonObject { ["user_id"] = api.UserId, ["title"] = item.Title, ["media_type"] = media.Type, [media.CoverField] = Optional(item.Cover) };
        switch (media.Type)
        {
            case "game": row["game_name"] = item.Title; row["game_platforms"] = "PC"; break;
            case "book": row["google_books_id"] = item.Id; row["authors"] = item.Author; row["total_pages"] = item.Pages; break;
            default: row["omdb_id"] = item.Id; row["year"] = item.Year; break;
        }
        Edit(new(media, row), true);
    }
    private void FindPeople()
    {
        var query = Field("Digite o nome ou ID (ex: 1234567)...");
        var results = Stack();
        int generation = 0;
        async Task Search()
        {
            int request = ++generation;
            results.Clear();
            if (Optional(query.Text) is not string input) return;
            await Task.Delay(320);
            if (request != generation) return;
            var pattern = Encode(input.TrimStart('@'));
            var people = await api.Select("profiles", "select=id,name,avatar_url,search_id,bio,banner_url&name=ilike.*" + pattern + "*&id=neq." + api.UserId + "&limit=20");
            var exact = await api.Select("profiles", "select=id,name,avatar_url,search_id,bio,banner_url&search_id=eq." + pattern + "&id=neq." + api.UserId + "&limit=1");
            var following = (await api.All("user_follows", "select=following_id&follower_id=eq." + api.UserId + "&order=following_id")).Select(r => Value(r, "following_id")).ToHashSet();
            if (request != generation) return;
            if (people.Count + exact.Count == 0) results.Add(Center(Text("Nenhum usuário encontrado", 15, Muted)));
            foreach (var person in exact.Concat(people).DistinctBy(RowId))
            {
                string id = RowId(person);
                bool followed = following.Contains(id);
                var toggle = Button(followed ? "Deixar de seguir" : "Seguir", async () =>
                {
                    if (followed) await api.Delete("user_follows", "follower_id=eq." + api.UserId + "&following_id=eq." + id);
                    else { await api.Insert("user_follows", new { follower_id = api.UserId, following_id = id }); await Notify(id, "follow"); }
                    await Search();
                }, !followed);
                var open = Link("Ver Perfil", async () =>
                {
                    var groups = await Task.WhenAll(Categories.Select(async m => (await api.Select(m.Table, "select=*&user_id=eq." + id + "&order=added_at.desc&limit=12")).Select(i => new Work(m, i))));
                    var details = Stack(Center(Avatar(person, 105)), Center(Heading(Value(person, "name"), 24)), Center(Text(Value(person, "bio"), 14, Muted)));
                    foreach (var entry in groups.SelectMany(g => g).OrderByDescending(w => w.Added).Take(30)) details.Add(Mini(entry, true));
                    Modal(details);
                }, Cyan);
                results.Add(Panel(Stack(Person(person, "@" + Value(person, "search_id")), Text(Value(person, "bio"), 14, Muted), Columns(2, [open, toggle]))));
            }
        }
        query.TextChanged += async (_, _) => { try { await Search(); } catch { results.Clear(); results.Add(Text("Erro ao buscar usuários.", 14, Coral)); } };
        body.Add(SearchBox(query));
        body.Add(results);
    }
}
