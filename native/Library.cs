using System.Text.Json.Nodes;
using static MediaHubly.Backend;
using Microsoft.Maui.Controls.Shapes;

namespace MediaHubly;

internal partial class HubPage
{
    private MediaKind kind = MediaKind.All[0];
    private string filter = "Todos", search = "", order = "Recentes";
    private int limit = 24;
    private static string Value(JsonNode? row, string field, string fallback = "") => Backend.Text(row, field, fallback);
    private static string RowId(JsonObject row) => Encode(Value(row, "id"));
    private static string? Optional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    private static View Strip(params View[] children) => new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = Row(children), HorizontalScrollBarVisibility = ScrollBarVisibility.Never };
    private static Grid Pair(View left, View right)
    {
        var grid = new Grid { ColumnSpacing = 10, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        grid.Add(left);
        grid.Add(right, 1);
        return grid;
    }
    private static View Picture(string? url, double height, double? width = null)
    {
        var frame = Panel(Text("Sem capa", 12, Muted), 0);
        frame.HeightRequest = height;
        frame.BackgroundColor = Raised;
        frame.StrokeThickness = 0;
        if (width.HasValue) frame.WidthRequest = width.Value;
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == "https")
            frame.Content = new Image { Source = new UriImageSource { Uri = uri, CachingEnabled = true, CacheValidity = TimeSpan.FromDays(7) }, Aspect = Aspect.AspectFill };
        else if (frame.Content is Label label) label.HorizontalTextAlignment = TextAlignment.Center;
        return frame;
    }
    private View KindTabs(int target)
    {
        return Strip(MediaKind.All.Select(k =>
        {
            var tab = Button(k.Label, () => { kind = k; ResetFilters(); return Navigate(target); }, kind == k);
            tab.ImageSource = Glyph(k.Icon, kind == k);
            return tab;
        }).ToArray());
    }
    private void ResetFilters() { filter = "Todos"; search = ""; limit = 24; }
    private static string ProgressText(JsonObject item)
    {
        if (item["current_season"] != null) return $"T{item["current_season"]} · Episódio {item["current_episode"] ?? 0}";
        if (item["current_page"] != null || item["pages_read"] != null) return $"Pág. {item["current_page"] ?? item["pages_read"]} de {item["total_pages"] ?? "?"}";
        if (item["hours_played"] != null) return $"{item["hours_played"]} h jogadas";
        return Value(item, "year", Value(item, "authors", Value(item, "genres")));
    }
    private static Label OneLine(string text, double size = 14, Color? color = null, bool bold = false)
    {
        var label = Text(text, size, color, bold);
        label.LineBreakMode = LineBreakMode.TailTruncation;
        label.MaxLines = 1;
        return label;
    }
    private async Task Library(int request)
    {
        Header("Minha biblioteca", "Filmes, séries, livros e jogos");
        body.Add(KindTabs(0));
        var busy = new ActivityIndicator { IsRunning = true, Color = Cyan };
        body.Add(busy);
        var items = await api.Library(kind);
        if (request != revision) return;
        body.Remove(busy);
        var rated = items.Where(i => i["user_rating"] != null).ToList();
        string avg = rated.Count == 0 ? "–" : rated.Average(i => Number(i, "user_rating")).ToString("0.0");
        body.Add(Stats(("Total", items.Count.ToString()), ("Em curso", items.Count(MediaKind.Active).ToString()), ("Concluídos", items.Count(MediaKind.Done).ToString()), ("Nota média", avg)));
        var active = items.Where(MediaKind.Active).Take(10).Select(i =>
        {
            var info = Stack(OneLine(MediaKind.Title(i), 15, White, true), OneLine(ProgressText(i), 12, Muted));
            info.WidthRequest = 165;
            var card = Panel(Row(Picture(MediaKind.Cover(i), 78, 55), info), 10);
            card.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(() => Edit(i)) });
            return card;
        }).ToArray();
        if (active.Length > 0) { body.Add(Text("Continuar", 19, bold: true)); body.Add(Strip(active)); }
        var input = Field("Buscar na biblioteca", search);
        var sort = Pick("Ordenar", ["Recentes", "Título", "Nota", "Status"], order);
        var results = Stack();
        var chips = new ContentView();
        var statusList = new[] { "Todos" }.Concat(kind.Statuses).Concat(items.Select(i => Value(i, "status"))).Where(s => s.Length > 0).Distinct();
        void Render()
        {
            results.Clear();
            chips.Content = Strip(statusList.Select(s => Button(s, () => { filter = s; limit = 24; Render(); return Task.CompletedTask; }, s == filter)).ToArray());
            var list = items.Where(i => (filter == "Todos" || Value(i, "status") == filter) && MediaKind.Title(i).Contains(search, StringComparison.CurrentCultureIgnoreCase));
            list = order switch
            {
                "Título" => list.OrderBy(MediaKind.Title),
                "Nota" => list.OrderByDescending(i => Number(i, "user_rating")),
                "Status" => list.OrderBy(i => Value(i, "status")),
                _ => list
            };
            var matches = list.ToList();
            if (matches.Count == 0) results.Add(Panel(Stack(Text(items.Count == 0 ? "Comece sua coleção" : "Nenhum título encontrado", 18, bold: true), Button("Descobrir " + kind.Label.ToLower(), () => Navigate(1), true))));
            else results.Add(Cards(matches.Take(limit).Select(i => Poster(MediaKind.Title(i), MediaKind.Cover(i), ProgressText(i), Value(i, "status"), Value(i, "user_rating"), () => { Edit(i); return Task.CompletedTask; }))));
            if (matches.Count > limit) results.Add(Button("Mostrar mais", () => { limit += 24; Render(); return Task.CompletedTask; }));
        }
        input.TextChanged += (_, e) => { search = e.NewTextValue ?? ""; limit = 24; Render(); };
        sort.SelectedIndexChanged += (_, _) => { order = sort.SelectedItem?.ToString() ?? "Recentes"; Render(); };
        body.Add(Pair(input, Button("+ Adicionar", () => Navigate(1), true)));
        body.Add(chips);
        body.Add(Pair(Text("Sua coleção", 19, bold: true), sort));
        body.Add(results);
        Render();
    }
    private static Grid Stats(params (string Title, string Value)[] values)
    {
        var grid = new Grid { ColumnSpacing = 6 };
        for (int i = 0; i < values.Length; i++)
        {
            grid.ColumnDefinitions.Add(new(GridLength.Star));
            grid.Add(Panel(Stack(Text(values[i].Title, 11, Muted), Text(values[i].Value, 21, Cyan, true)), new Thickness(8, 12)), i);
        }
        return grid;
    }
    private Grid Cards(IEnumerable<View> views)
    {
        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 16 };
        int columns = Math.Clamp((int)((Width - (wide ? 250 : 24)) / 160), 2, 8);
        for (int i = 0; i < columns; i++) grid.ColumnDefinitions.Add(new(GridLength.Star));
        int count = 0;
        foreach (var view in views)
        {
            if (count % columns == 0) grid.RowDefinitions.Add(new(GridLength.Auto));
            grid.Add(view, count % columns, count / columns);
            count++;
        }
        return grid;
    }
    private View Poster(string title, string? cover, string info, string status, string rating, Func<Task> open)
    {
        var poster = new Grid();
        poster.Add(Picture(cover, wide ? 235 : 215));
        if (rating.Length > 0)
        {
            var badge = Panel(Text("★ " + rating, 12, Color.FromArgb("#FFD36B"), true), new Thickness(8, 4));
            badge.HorizontalOptions = LayoutOptions.End;
            badge.VerticalOptions = LayoutOptions.Start;
            badge.Margin = 8;
            poster.Add(badge);
        }
        var details = Stack(OneLine(title, 15, White, true), OneLine(info, 12, Muted), Button(status.Length > 0 ? status : "Editar", open));
        details.Padding = new Thickness(10, 0, 10, 10);
        var card = Panel(Stack(poster, details), 0);
        poster.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(async () => { try { await open(); } catch (Exception e) { await DisplayAlertAsync("MediaHubly", e.Message, "OK"); } }) });
        return card;
    }
    private void Edit(JsonObject item)
    {
        var media = kind;
        var status = Value(item, "status", "Wishlist");
        var picker = Pick("Status", media.Statuses.Append(status).Distinct(), status);
        var rating = Pick("Nota", Enumerable.Range(1, 10).Select(x => x.ToString()).Prepend("Sem nota"), Value(item, "user_rating", "Sem nota"));
        var review = Multiline("Sua resenha", Value(item, "review"));
        var fields = Stack(Text(MediaKind.Title(item), 24, bold: true), Text("Status", 13, Muted), picker, Text("Nota", 13, Muted), rating);
        Dictionary<string, Entry> numbers = new();
        void Numeric(string key, string label)
        {
            var input = Field(label, Value(item, key, key == "current_page" ? Value(item, "pages_read") : ""), Keyboard.Numeric);
            fields.Add(Text(label, 13, Muted)); fields.Add(input); numbers.Add(key, input);
        }
        var platinum = new Switch { IsToggled = item["platinum_earned"]?.GetValue<bool>() == true };
        if (media.Type == "series") { Numeric("current_season", "Temporada"); Numeric("current_episode", "Episódio"); }
        if (media.Type == "book") { Numeric("current_page", "Página atual"); Numeric("total_pages", "Total de páginas"); }
        if (media.Type == "game") { Numeric("hours_played", "Horas jogadas"); fields.Add(Row(platinum, Text("Platinado"))); }
        fields.Add(review);
        string match = "id=eq." + RowId(item) + "&" + api.Own;
        fields.Add(Button("Salvar alterações", async () =>
        {
            var patch = new JsonObject { ["status"] = picker.SelectedItem?.ToString(), ["review"] = Optional(review.Text) };
            patch["user_rating"] = int.TryParse(rating.SelectedItem?.ToString(), out int score) ? score : null;
            foreach (var (key, input) in numbers)
            {
                if (Optional(input.Text) == null) patch[key] = null;
                else if (int.TryParse(input.Text, out int n) && n >= 0) patch[key] = n;
                else if (key == "hours_played" && decimal.TryParse(input.Text.Replace(',', '.'), System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var hours) && hours >= 0) patch[key] = hours;
                else throw new Exception("Confira o valor de " + input.Placeholder);
            }
            if (media.Type == "game") patch["platinum_earned"] = platinum.IsToggled;
            if (media.Type == "book") patch["pages_read"] = patch["current_page"]?.DeepClone();
            await api.Update(media.Table, match, patch);
            await Navigation.PopModalAsync();
            await Navigate(0);
        }, true));
        fields.Add(Button("Remover da biblioteca", async () =>
        {
            if (!await Navigation.ModalStack.Last().DisplayAlertAsync("Remover título", MediaKind.Title(item), "Remover", "Cancelar")) return;
            await api.Delete(media.Table, match);
            await Navigation.PopModalAsync();
            await Navigate(0);
        }));
        Modal(fields);
    }
    private void Modal(VerticalStackLayout fields)
    {
        fields.Insert(0, Button("Voltar", async () => await Navigation.PopModalAsync()));
        fields.Padding = 22;
        fields.MaximumWidthRequest = 640;
        var page = new ContentPage { BackgroundColor = Bg, Content = new ScrollView { Content = fields } };
        _ = Navigation.PushModalAsync(page);
    }
    private void Discover()
    {
        Header("Descobrir", "Encontre um título para adicionar à sua biblioteca.");
        body.Add(KindTabs(1));
        var media = kind;
        var query = Field("Buscar " + media.Label.ToLower());
        var status = Pick("Adicionar como", media.Statuses, "Wishlist");
        var results = Stack();
        async Task Add(SearchItem item)
        {
            if (Optional(item.Title) == null) throw new Exception("Digite o título.");
            var row = new JsonObject { ["user_id"] = api.UserId, ["title"] = item.Title, ["status"] = status.SelectedItem?.ToString(), ["media_type"] = media.Type, [media.CoverField] = Optional(item.Cover) };
            switch (media.Type)
            {
                case "game": row["game_name"] = item.Title; row["game_platforms"] = "PC"; break;
                case "book": row["google_books_id"] = item.Id; row["authors"] = item.Author; row["total_pages"] = item.Pages; break;
                default: row["omdb_id"] = item.Id; row["year"] = item.Year; break;
            }
            await api.Insert(media.Table, row);
            kind = media;
            ResetFilters();
            await Navigate(0);
        }
        var find = Button("Buscar", async () =>
        {
            if (Optional(query.Text) == null) return;
            results.Clear();
            results.Add(Text("Buscando…", 14, Muted));
            var found = await Catalog.Search(media, query.Text);
            results.Clear();
            if (found.Count == 0) results.Add(Text("Nenhum resultado. Tente outro título."));
            else results.Add(Cards(found.Select(i => Poster(i.Title, i.Cover, i.Author ?? i.Year ?? "", "+ Adicionar", "", () => Add(i)))));
        }, true);
        query.Completed += (_, _) => ((IButtonController)find).SendClicked();
        body.Add(Pair(query, find));
        body.Add(Pair(Text("Adicionar como", 14, Muted), status));
        body.Add(results);
        var title = Field("Título");
        var cover = Field("URL da capa (opcional)");
        body.Add(Panel(Stack(Text("Cadastro manual", 18, bold: true), title, cover, Button("Adicionar à biblioteca", () => Add(new("manual-" + Guid.NewGuid(), title.Text?.Trim() ?? "", cover.Text, null))))));
    }
}
