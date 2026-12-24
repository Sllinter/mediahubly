using Microsoft.Maui.Controls.Shapes;

namespace MediaHubly;

internal partial class HubPage
{
    private static readonly string[] LibraryOrders = ["DATA ADICIONADO", "DATA ANTIGA", "MELHOR AVALIAÇÃO", "PIOR AVALIAÇÃO", "A-Z", "Z-A"];
    private Thickness LibraryPadding()
    {
        var layout = new LibraryLayout(PageWidth);
        return new Thickness(layout.Inset, 16, layout.Inset, layout.Mobile ? 96 : 48);
    }

    private async Task Library(int request)
    {
        var host = scroll;
        var loading = new ActivityIndicator { Color = Cyan, IsRunning = true };
        body.Add(loading);
        var items = await Collection();
        if (request != revision) return;
        body.Remove(loading);
        var layout = new LibraryLayout(PageWidth);
        var matches = new List<Work>();
        var slots = new Dictionary<int, View>();
        var canvas = new AbsoluteLayout();
        var controls = new VerticalStackLayout();
        double previousWidth = 0;
        int generation = 0;
        (int Start, int End) visible = (-1, -1);

        void Draw()
        {
            if (request != revision || canvas.Width <= 0 || host.Height <= 0) return;
            var width = canvas.Width;
            int count = matches.Count + 1; // Last slot is the "Expandir" card.
            var height = layout.Height(width, count);
            if (Math.Abs(canvas.HeightRequest - height) > .1) canvas.HeightRequest = height;
            var range = layout.Visible(width, count, host.ScrollY - canvas.Y, host.Height);
            if (range == visible && Math.Abs(width - previousWidth) < .1) return;
            visible = range;
            previousWidth = width;
            foreach (int key in slots.Keys.Where(k => k < range.Start || k >= range.End).ToArray())
            {
                canvas.Remove(slots[key]);
                slots.Remove(key);
            }
            double step = layout.RowHeight(width) + layout.Gap;
            double cell = layout.CellWidth(width);
            for (int i = range.Start; i < range.End; i++)
            {
                if (!slots.TryGetValue(i, out var view))
                {
                    view = i == matches.Count ? ExpandLibrary(layout) : LibraryCard(matches[i], layout);
                    slots[i] = view;
                    canvas.Add(view);
                }
                AbsoluteLayout.SetLayoutBounds(view, new Rect(i % layout.Columns * (cell + layout.Gap),
                    i / layout.Columns * step, cell, layout.RowHeight(width)));
            }
        }

        void Scroll()
        {
            if (request != revision) return;
            if (layout.Mobile && controls.Y >= 0)
                controls.TranslationY = Math.Max(0, host.ScrollY - controls.Y);
            Draw();
        }

        void Refresh(bool resetPosition = true)
        {
            if (request != revision) return;
            var rows = items.Where(i => (kind == null || kind == i.Media)
                && i.Title.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                && LibraryRules.Matches(i.Status, filter));
            matches = (order switch
            {
                "DATA ANTIGA" => rows.OrderBy(i => i.Added),
                "MELHOR AVALIAÇÃO" => rows.OrderByDescending(i => i.Rating),
                "PIOR AVALIAÇÃO" => rows.OrderBy(i => i.Rating),
                "A-Z" => rows.OrderBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase),
                "Z-A" => rows.OrderByDescending(i => i.Title, StringComparer.CurrentCultureIgnoreCase),
                _ => rows
            }).ToList();
            slots.Clear();
            canvas.Clear();
            visible = (-1, -1);
            if (resetPosition && controls.Y >= 0 && host.ScrollY > controls.Y + 1)
                _ = host.ScrollToAsync(0, controls.Y, false);
            Draw();
        }

        void Compose()
        {
            generation++;
            var version = generation;
            host.Body.Clear();
            host.Body.Padding = LibraryPadding();
            host.Body.Spacing = layout.Mobile ? 16 : 32;
            var query = Field("Pesquisar...", search);
            var summary = LibrarySummary(query, items, layout);
            var first = Stack(summary);
            first.Spacing = 16;
            if (!layout.Mobile) first.Add(LibraryBanner(layout));
            host.Body.Add(first);
            controls = LibraryFilters(layout, () => { if (version == generation) Refresh(); });
            host.Body.Add(controls);
            canvas = new AbsoluteLayout { HeightRequest = 350 };
            canvas.SizeChanged += (_, _) => Dispatcher.Dispatch(() => { if (version == generation) Scroll(); });
            host.Body.Add(canvas);
            if (layout.Mobile) host.Body.Add(LibraryBanner(layout));
            query.TextChanged += (_, args) =>
            {
                if (request != revision || version != generation) return;
                search = args.NewTextValue ?? "";
                Refresh();
            };
            Refresh(false);
        }

        host.Scrolled += (_, _) => Scroll();
        host.SizeChanged += (_, _) =>
        {
            if (request != revision || host.Width <= 0) return;
            var next = new LibraryLayout(host.Width);
            if (next.Band != layout.Band)
            {
                layout = next;
                Compose();
            }
            Scroll();
        };
        Compose();
    }

    private static View LibrarySummary(Entry query, List<Work> items, LibraryLayout layout)
    {
        var small = layout.Mobile;
        query.FontSize = small ? 14 : 16;
        query.MinimumHeightRequest = 0;
        query.HeightRequest = small ? 42 : 46;
        var searchBox = (Border)SearchBox(query);
        searchBox.MaximumWidthRequest = 576;
        searchBox.VerticalOptions = LayoutOptions.Center;
        searchBox.HorizontalOptions = LayoutOptions.Fill;
        searchBox.BackgroundColor = Surface;
        query.Focused += (_, _) => { searchBox.BackgroundColor = Color.FromArgb("#151820"); searchBox.Stroke = Blue; };
        query.Unfocused += (_, _) => searchBox.BackgroundColor = Surface;
        View Count(string label, string glyph, Color color, int number)
        {
            var info = Stack(Heading(number.ToString(), small ? 12 : 14), Text(label, small ? 8 : 9, Muted, true));
            info.Spacing = 0;
            var group = Row(Icon(glyph, color, small ? 16 : 20), info);
            group.Spacing = 8;
            return Panel(Center(group), new Thickness(small ? 12 : 20, small ? 8 : 12));
        }
        var platinum = Count("PLATINAS", "\ue373", Color.FromArgb("#ffd700"), items.Count(i => i.Media.Type == "game" &&
            (i.Status is "Platinum" or "Platinado" || i.Status is "Completed" or "Zerado" or "Finalizado" && i.Rating == 10)));
        var total = Count("ITENS", "\ue100", Color.FromArgb("#00a3ff"), items.Count);
        if (small) return Stack(Columns(2, [platinum, total], 8), searchBox);
        var left = new Grid();
        searchBox.HorizontalOptions = LayoutOptions.Start;
        left.SizeChanged += (_, _) =>
        {
            if (left.Width > 0) searchBox.WidthRequest = Math.Min(576, left.Width);
        };
        left.Add(searchBox);
        var pair = Pair(left, Row(platinum, total));
        pair.ColumnSpacing = 16;
        return pair;
    }

    private View LibraryBanner(LibraryLayout layout)
    {
        bool mobile = layout.Mobile;
        var banner = new Grid { MinimumHeightRequest = mobile ? 160 : 280, BackgroundColor = Color.FromArgb("#0F0518") };
        if (Uri.TryCreate(Value(account, "banner_url"), UriKind.Absolute, out var uri) && uri.Scheme == "https")
        {
            // The image fills the banner without imposing the photo's intrinsic dimensions.
            var background = new AbsoluteLayout();
            var image = new Image { Source = uri, Aspect = Aspect.AspectFill, Opacity = .6 };
            AbsoluteLayout.SetLayoutBounds(image, new Rect(0, 0, 1, 1));
            AbsoluteLayout.SetLayoutFlags(image, Microsoft.Maui.Layouts.AbsoluteLayoutFlags.All);
            background.Add(image);
            banner.Add(background);
        }
        else
        {
            var gradient = Gradient("#0F0518", "#2A1235", "#450a1f");
            gradient.EndPoint = new Point(1, 0);
            banner.Background = gradient;
        }
        banner.Add(new BoxView { Background = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0), EndPoint = new Point(0, 1),
            GradientStops = { new(Colors.Transparent, .5f), new(Color.FromArgb("#e607090e"), 1) }
        }});
        var avatar = (Border)Avatar(account, mobile ? 80 : 140);
        avatar.StrokeThickness = mobile ? 2 : 4;
        avatar.Stroke = Color.FromArgb("#1a1025");
        var name = Heading(DisplayName.ToUpperInvariant(), mobile ? 20 : 48);
        name.MaxLines = 2;
        name.LineBreakMode = LineBreakMode.TailTruncation;
        var since = DateTime.TryParse(Value(account, "created_at"), out var date) ? date.ToString("MMMM 'de' yyyy", new System.Globalization.CultureInfo("pt-BR")) : "";
        var dot = new BoxView { WidthRequest = mobile ? 6 : 8, HeightRequest = mobile ? 6 : 8, CornerRadius = 4, Color = Cyan, VerticalOptions = LayoutOptions.Center };
        var active = Row(dot, Text("Ativo desde " + since, mobile ? 10 : 14, Color.FromArgb("#d1d5db")));
        active.IsVisible = since.Length > 0;
        var edit = LibraryAction("EDITAR PERFIL", () => { EditProfile(); return Task.CompletedTask; }, false);
        edit.CornerRadius = mobile ? 12 : 24;
        edit.HeightRequest = mobile ? 40 : 48;
        edit.FontSize = mobile ? 12 : 14;
        edit.Padding = new Thickness(24, 0);
        edit.VerticalOptions = LayoutOptions.End;
        View content;
        if (mobile)
        {
            var group = Stack(Center(avatar), Center(name), Center(active), edit);
            group.Spacing = 12;
            content = group;
        }
        else
        {
            var labels = Stack(name, active);
            labels.VerticalOptions = LayoutOptions.Center;
            var row = new Grid { ColumnSpacing = 32, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
            row.Add(avatar); row.Add(labels, 1); row.Add(edit, 2);
            content = row;
        }
        content.VerticalOptions = LayoutOptions.End;
        content.Margin = mobile ? new Thickness(16, 32, 16, 16) : 40;
        banner.Add(content);
        var panel = Panel(banner, 0);
        panel.StrokeShape = new RoundRectangle { CornerRadius = mobile ? 16 : 32 };
        return panel;
    }
}
