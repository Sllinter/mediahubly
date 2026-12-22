using System.Text.Json.Nodes;
using static MediaHubly.Backend;
using Microsoft.Maui.Controls.Shapes;

namespace MediaHubly;

internal partial class HubPage
{
    private MediaKind? kind;
    private string filter = "Todos", search = "", order = "DATA ADICIONADO";
    private int limit = 24;
    private static string Value(JsonNode? row, string field, string fallback = "") => Backend.Text(row, field, fallback);
    private static string RowId(JsonObject row) => Encode(Value(row, "id"));
    private static string? Optional(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    private static View Strip(params View[] children) => new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = Row(children), HorizontalScrollBarVisibility = ScrollBarVisibility.Default };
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


    private record Work(MediaKind Media, JsonObject Item)
    {
        public string Title => MediaKind.Title(Item);
        public string Cover => MediaKind.Cover(Item);
        public string Status => Value(Item, "status");
        public double Rating => Number(Item, "user_rating");
        public bool Platinum => Media.Type == "game" && (Status is "Platinado" or "Platinum" || Item["platinum_earned"]?.GetValue<bool>() == true || MediaKind.Done(Item) && Rating == 10);
        public DateTime Added => DateTimeOffset.TryParse(Value(Item, "added_at"), out var date) ? date.LocalDateTime : DateTime.MinValue;
    }
    private async Task<List<Work>> Collection()
    {
        var groups = await Task.WhenAll(Categories.Select(async media => (await api.Library(media)).Select(row => new Work(media, row))));
        return groups.SelectMany(rows => rows).OrderByDescending(entry => entry.Added).ToList();
    }
    private static string Normalize(string status) => status.ToUpperInvariant() switch
    {
        "ZERADO" or "LIDO" or "ASSISTIDO" or "COMPLETED" => "Finalizado",
        "PLAYING" => "Jogando",
        "READING" => "Lendo",
        "WATCHING" => "Assistindo",
        "PLATINUM" => "Platinado",
        "DROPPED" => "Abandonado",
        "PAUSED" => "Pausado",
        "QUERO JOGAR" or "QUERO LER" or "QUERO ASSISTIR" => "Wishlist",
        _ => status
    };
    private static Border StatusTag(string status)
    {
        var state = Normalize(status);
        var tag = Panel(Text(status.ToUpperInvariant(), 9, state is "Pausado" or "Platinado" ? Bg : White, true), new Thickness(8, 4));
        tag.BackgroundColor = Color.FromArgb(state switch
        {
            "Finalizado" => "#22c55e",
            "Jogando" or "Assistindo" or "Lendo" => "#00A3FF",
            "Pausado" => "#FF9900",
            "Abandonado" => "#ef4444",
            "Platinado" => "#FFD700",
            _ => "#6b7280"
        });
        tag.StrokeShape = new RoundRectangle { CornerRadius = 4 };
        tag.StrokeThickness = 0;
        tag.HorizontalOptions = LayoutOptions.Start;
        tag.VerticalOptions = LayoutOptions.Start;
        return tag;
    }
    private static View Avatar(JsonObject? profile, double size)
    {
        string name = Optional(Value(profile, "name")) ?? "M";
        var frame = Panel(Center(Heading(name[..1].ToUpper(), size * .4, Cyan)), 0);
        if (Optional(Value(profile, "avatar_url")) is string url && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == "https")
            frame.Content = new Image { Source = uri, Aspect = Aspect.AspectFill };
        frame.WidthRequest = frame.HeightRequest = size;
        frame.BackgroundColor = Color.FromArgb("#1A1025");
        frame.StrokeShape = new RoundRectangle { CornerRadius = size > 100 ? 28 : size / 2 };
        frame.VerticalOptions = LayoutOptions.Center;
        return frame;
    }
    private View Banner(JsonObject? profile, bool library = true)
    {
        var banner = new Grid { MinimumHeightRequest = wide ? 265 : 188, Background = Gradient("#0F0518", "#2A1235", "#450a1f") };
        if (Optional(Value(profile, "banner_url")) is string url && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == "https")
            banner.Add(new Image { Source = uri, Aspect = Aspect.AspectFill, Opacity = .6, HeightRequest = wide ? 265 : 237 });
        banner.Add(new BoxView { Background = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1), GradientStops = { new(Colors.Transparent, 0), new(Color.FromArgb("#df07090e"), 1) } } });
        var avatar = Avatar(profile, wide ? 140 : 78);
        var name = Heading(Value(profile, "name", DisplayName).ToUpperInvariant(), wide ? 42 : 21);
        var since = DateTime.TryParse(Value(profile, "created_at"), out var date) ? date.ToString("MMMM 'de' yyyy", new System.Globalization.CultureInfo("pt-BR")) : "";
        var subtitle = Text(library ? "●   Ativo desde " + since : Value(profile, "bio"), wide ? 14 : 12, Muted);
        subtitle.IsVisible = library ? since.Length > 0 : subtitle.Text.Length > 0;
        var edit = Button("EDITAR PERFIL", () => { EditProfile(); return Task.CompletedTask; });
        edit.CornerRadius = wide ? 22 : 12;
        edit.BackgroundColor = Color.FromArgb("#30FFFFFF");
        edit.VerticalOptions = LayoutOptions.End;
        edit.BorderColor = Color.FromArgb("#50FFFFFF");
        edit.BorderWidth = 1;
        View layout;
        if (wide)
        {
            var inner = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 28 };
            inner.Add(avatar);
            var labels = Stack(name, subtitle);
            labels.VerticalOptions = LayoutOptions.Center;
            inner.Add(labels, 1);
            inner.Add(edit, 2);
            layout = inner;
        }
        else layout = Stack(Center(avatar), Center(name), Center(subtitle), edit);
        layout.VerticalOptions = LayoutOptions.End;
        layout.Margin = wide ? 36 : 16;
        banner.Add(layout);
        var panel = Panel(banner, 0);
        panel.StrokeShape = new RoundRectangle { CornerRadius = wide ? 30 : 16 };
        return panel;
    }
    private async Task Library(int request)
    {
        var query = Field("Pesquisar...", search);
        var searchBox = SearchBox(query);
        searchBox.MaximumWidthRequest = 576;
        var loading = new ActivityIndicator { Color = Cyan, IsRunning = true };
        body.Add(loading);
        var items = await Collection();
        if (request != revision) return;
        body.Remove(loading);
        View Count(string title, string glyph, Color color, int number)
        {
            var info = Stack(Heading(number.ToString(), 14), Text(title, 9, Muted, true));
            info.Spacing = 0;
            return Panel(Center(Row(Icon(glyph, color), info)), new Thickness(18, 9));
        }
        var counts = Columns(2, [Count("PLATINAS", "\ue373", Yellow, items.Count(i => i.Platinum)), Count("ITENS", "\ue100", Blue, items.Count)]);
        if (wide) body.Add(Pair(searchBox, counts));
        else { body.Add(counts); body.Add(searchBox); }
        if (wide) body.Add(Banner(account));
        var types = new ContentView();
        var filters = new ContentView();
        var results = Stack();
        var sort = Pick("Filtrar", ["DATA ADICIONADO", "DATA ANTIGA", "MELHOR AVALIAÇÃO", "PIOR AVALIAÇÃO", "A-Z", "Z-A"], order);
        sort.FontSize = 12;
        var add = Button("+   ADICIONAR NOVO ITEM", () => Go(1), true);
        add.CornerRadius = wide ? 25 : 12;
        add.HeightRequest = 48;
        if (wide) body.Add(Pair(types, add)); else body.Add(types);
        var sortBox = Row(Text("FILTRAR", 11, Muted, true), sort);
        if (PageWidth > 1350) body.Add(Pair(filters, sortBox));
        else { body.Add(filters); body.Add(sortBox); }
        if (!wide) body.Add(add);
        body.Add(results);
        if (!wide) body.Add(Banner(account));
        void Render()
        {
            results.Clear();
            var matches = items.Where(i => (kind == null || i.Media == kind) && i.Title.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                && (filter == "Todos" || Normalize(i.Status) == filter || filter == "Finalizado" && MediaKind.Done(i.Item)));
            var list = (order switch
            {
                "DATA ANTIGA" => matches.OrderBy(i => i.Added),
                "MELHOR AVALIAÇÃO" => matches.OrderByDescending(i => i.Rating),
                "PIOR AVALIAÇÃO" => matches.OrderBy(i => i.Rating),
                "A-Z" => matches.OrderBy(i => i.Title),
                "Z-A" => matches.OrderByDescending(i => i.Title),
                _ => matches
            }).ToList();
            var cards = list.Take(limit).Select(i => Poster(i)).ToList();
            if (list.Count == 0) results.Add(Center(Text(items.Count == 0 ? "Biblioteca vazia" : "Nenhum item encontrado", 16, Muted)));
            if (list.Count <= limit)
            {
                var expand = Panel(Stack(Icon("\ue13d", Cyan, 36), Center(Heading("Expandir", 18)), Center(Text("SUA COLEÇÃO", 11, Muted, true))));
                expand.StrokeDashArray = new DoubleCollection { 5, 4 };
                expand.MinimumHeightRequest = 220;
                if (expand.Content is View label) label.VerticalOptions = LayoutOptions.Center;
                cards.Add(Tap(expand, () => Go(1)));
            }
            results.Add(Cards(cards));
            if (list.Count > limit) results.Add(Button("Mostrar mais", () => { limit += 24; Render(); return Task.CompletedTask; }));
        }
        void Controls()
        {
            var choices = Categories.Cast<MediaKind?>().Prepend(null);
            var tabs = Panel(Strip(choices.Select(m => Tab(m?.Label.ToUpperInvariant() ?? "TODOS", m?.Icon ?? "\ue529", kind == m, () =>
            {
                kind = m; filter = "Todos"; limit = 24; Controls(); Render(); return Task.CompletedTask;
            })).ToArray()), 4);
            tabs.StrokeShape = new RoundRectangle { CornerRadius = 25 };
            types.Content = tabs;
            string[] statuses = kind?.Statuses ?? ["Wishlist", "Jogando", "Assistindo", "Lendo", "Finalizado", "Pausado", "Abandonado", "Platinado"];
            filters.Content = Strip(statuses.Prepend("Todos").Select(s => Tab(s, "", filter == s, () =>
            {
                filter = s; limit = 24; Controls(); Render(); return Task.CompletedTask;
            })).ToArray());
        }
        query.TextChanged += (_, e) => { search = e.NewTextValue ?? ""; limit = 24; Render(); };
        sort.SelectedIndexChanged += (_, _) => { order = sort.SelectedItem?.ToString() ?? "DATA ADICIONADO"; Render(); };
        Controls();
        Render();
    }
    private int CardColumns => PageWidth switch { >= 1536 => 6, >= 1280 => 5, >= 1024 => 4, >= 640 => 3, _ => 2 };
    private Grid Cards(IEnumerable<View> views) => Columns(CardColumns, views, wide ? 22 : 12);
    private View Poster(Work work, bool readOnly = false)
    {
        var frame = new Grid();
        double width = (Math.Min(1920, PageWidth) - (wide ? 64 : 28) - (CardColumns - 1) * (wide ? 22 : 12)) / CardColumns;
        var picture = Picture(work.Cover, Math.Clamp(width * 4 / 3, 165, 365));
        frame.Add(picture);
        var badge = StatusTag(work.Status);
        badge.Margin = wide ? 14 : 8;
        badge.IsVisible = work.Status.Length > 0;
        frame.Add(badge);
        var type = Panel(Icon(work.Media.Icon, White, 15), 7);
        type.BackgroundColor = Color.FromArgb("#da000000");
        type.HorizontalOptions = LayoutOptions.End;
        type.VerticalOptions = LayoutOptions.Start;
        type.Margin = wide ? 14 : 8;
        frame.Add(type);
        if (work.Rating > 0)
        {
            var rating = Panel(Text("★  " + work.Rating, 12, Yellow, true), new Thickness(8, 4));
            rating.BackgroundColor = Colors.Black;
            rating.HorizontalOptions = LayoutOptions.End;
            rating.VerticalOptions = LayoutOptions.End;
            rating.Margin = 10;
            frame.Add(rating);
        }
        var title = Heading(work.Title.ToUpperInvariant(), wide ? 16 : 14);
        title.MaxLines = 2;
        title.LineBreakMode = LineBreakMode.TailTruncation;
        var details = Stack();
        if (readOnly) details.Add(title);
        else
        {
            var edit = IconAction("\ue1f9", "Editar " + work.Title, () => { Edit(work); return Task.CompletedTask; }, White);
            details.Add(Pair(title, edit));
        }
        details.Add(OneLine(ProgressText(work.Item).ToUpperInvariant(), 10, Muted, true));
        details.Spacing = 4;
        details.Padding = new Thickness(wide ? 16 : 10, 6, 10, 14);
        var card = Panel(Stack(frame, details), 0);
        var hover = new PointerGestureRecognizer();
        hover.PointerEntered += (_, _) => { card.Stroke = Cyan; title.TextColor = Cyan; };
        hover.PointerExited += (_, _) => { card.Stroke = Line; title.TextColor = White; };
        card.GestureRecognizers.Add(hover);
        Tap(frame, () => { Details(work, readOnly); return Task.CompletedTask; });
        Tap(title, () => { Details(work, readOnly); return Task.CompletedTask; });
        return card;
    }
    private void Details(Work work, bool readOnly = false)
    {
        var info = Stack(Center(Picture(work.Cover, 250, 176)), Center(Heading(work.Title, 24)), Center(Text(work.Media.Label + "  ·  " + ProgressText(work.Item), 14, Muted)));
        if (work.Status.Length > 0) info.Add(Center(StatusTag(work.Status)));
        if (work.Rating > 0) info.Add(Center(Heading($"★  {work.Rating}/10", 20, Yellow)));
        foreach (string field in new[] { "authors", "genres", "game_platforms", "review" })
            if (Optional(Value(work.Item, field)) is string value) info.Add(Text(value, 15));
        if (!readOnly) info.Add(Button("Editar", async () => { await Navigation.PopModalAsync(); Edit(work); }, true));
        Modal(info);
    }
    private void Modal(VerticalStackLayout fields)
    {
        var close = Link("←   Voltar", async () => await Navigation.PopModalAsync(), Cyan);
        close.HorizontalOptions = LayoutOptions.Start;
        fields.Insert(0, close);
        fields.Spacing = 14;
        fields.Padding = 20;
        fields.WidthRequest = Math.Min(650, PageWidth);
        var page = new ContentPage { SafeAreaEdges = SafeAreaEdges.All, BackgroundColor = Bg, Content = new ScrollView { Content = Center(fields) } };
        _ = Navigation.PushModalAsync(page);
    }
}
