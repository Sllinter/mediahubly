using Microsoft.Maui.Controls.Shapes;

namespace MediaHubly;

internal partial class HubPage
{
    private static readonly string[] LibraryOrders = LibraryIndex<Work>.Orders;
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
        var (index, platinum) = await Task.Run(async () =>
        {
            var groups = await Task.WhenAll(Categories.Select(async media =>
            {
                var rows = await api.Library(media);
                return rows.Select(row =>
                {
                    var item = new Work(media, row);
                    var cover = Value(row, "image_url", Value(row, "image", item.Cover));
                    return new LibraryEntry<Work>(item, media.Type, item.Title,
                        LibraryRules.Badge(item.Status), item.Added, item.Rating, LibraryRules.Thumbnail(cover));
                });
            }));
            var entries = groups.SelectMany(group => group).OrderByDescending(i => i.Added).ToArray();
            int count = entries.Count(i => i.Type == "game" && (i.Badge == "PLATINADO"
                || (i.Badge is "ZERADO" or "FINALIZADO" && i.Rating == 10)));
            return (new LibraryIndex<Work>(entries), count);
        });
        if (request != revision) return;
        body.Remove(loading);
        var layout = new LibraryLayout(PageWidth);
        int[] matches = index.All;
        var canvas = new AbsoluteLayout();
        var controls = new VerticalStackLayout();
        LibraryTile?[] slots = [];
        bool android = DeviceInfo.Current.Platform == DevicePlatform.Android;
        var covers = new CoverQueue<LibraryCover.Ready>(android ? 4 : 6, (android ? 36L : 80L) * 1024 * 1024,
            LibraryCover.Prepare, (key, bitmap) =>
            {
                if (request != revision) return;
                foreach (var tile in slots) tile?.Cover.Supply(key, bitmap);
            }, MainThread.BeginInvokeOnMainThread);
        double plannedY = double.NegativeInfinity;
        (int Start, int End) planned = (-1, -1);
        View? expand = null;
        int generation = 0;
        double previousWidth = 0;
        bool queued = false;
        CancellationTokenSource? pending = null;
        (int Start, int End) visible = (-1, -1);
        Action render = Draw;

        void Draw()
        {
            queued = false;
            if (request != revision || canvas.Width <= 0 || host.Height <= 0) return;
            double width = canvas.Width;
            int count = matches.Length + 1;
            var range = layout.Visible(width, count, host.ScrollY - canvas.Y, host.Height);
            int capacity = layout.Capacity(width, host.Height);
            if (range == visible && capacity == slots.Length && Math.Abs(width - previousWidth) < .1) return;
            visible = range;
            if (range != planned || Math.Abs(previousWidth - width) >= .1)
            {
                bool forward = host.ScrollY >= plannedY;
                plannedY = host.ScrollY;
                planned = range;
                var order = layout.CoverOrder(width, matches.Length, host.ScrollY - canvas.Y, host.Height, forward);
                covers.Plan(order.Select(i => index[matches[i]].Cover));
            }
            previousWidth = width;
            double height = layout.Height(width, count);
            if (Math.Abs(canvas.HeightRequest - height) > .1) canvas.HeightRequest = height;
            if (capacity != slots.Length)
            {
                for (int j = capacity; j < slots.Length; j++)
                    if (slots[j] is { } old) canvas.Remove(old.Root);
                Array.Resize(ref slots, capacity);
            }

            double row = layout.RowHeight(width);
            double cell = layout.CellWidth(width);
            // Yield between groups of newly constructed native controls, including on first load.
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            bool created = false, remaining = false;
            for (int i = range.Start; i < range.End; i++)
            {
                View view;
                if (i == matches.Length)
                {
                    if (expand == null) canvas.Add(expand = ExpandLibrary(layout));
                    view = expand;
                }
                else
                {
                    int key = LibraryLayout.Slot(i, capacity);
                    var tile = slots[key];
                    if (tile == null)
                    {
                        if (created && System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds >= 7)
                        {
                            remaining = true;
                            continue;
                        }
                        slots[key] = tile = LibraryCard(layout, covers);
                        canvas.Add(tile.Root);
                        created = true;
                    }
                    tile.Show(i, index[matches[i]]);
                    view = tile.Root;
                }
                var bounds = new Rect(i % layout.Columns * (cell + layout.Gap),
                    i / layout.Columns * (row + layout.Gap), cell, row);
                if (AbsoluteLayout.GetLayoutBounds(view) != bounds) AbsoluteLayout.SetLayoutBounds(view, bounds);
                if (!view.IsVisible) view.IsVisible = true;
            }
            for (int key = 0; key < slots.Length; key++)
            {
                var tile = slots[key];
                if (tile != null && (tile.Position < range.Start || tile.Position >= range.End
                    || tile.Position >= matches.Length || LibraryLayout.Slot(tile.Position, capacity) != key))
                    tile.Hide();
            }
            if (expand != null && range.End != count) expand.IsVisible = false;
            if (remaining)
            {
                visible = (-1, -1);
                if (!queued) queued = host.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(8), Draw);
            }
        }

        void Scroll()
        {
            if (request != revision) return;
            if (layout.Mobile && controls.Y >= 0)
            {
                double y = Math.Max(0, host.ScrollY - controls.Y);
                if (controls.TranslationY != y) controls.TranslationY = y;
            }
            if (queued) return;
            if (canvas.Width > 0 && Math.Abs(canvas.Width - previousWidth) < .1
                && slots.Length == layout.Capacity(canvas.Width, host.Height)
                && visible == layout.Visible(canvas.Width, matches.Length + 1, host.ScrollY - canvas.Y, host.Height)) return;
            queued = true;
            if (!host.Dispatcher.Dispatch(render)) queued = false;
        }

        async Task Refresh(bool typing = false, bool resetPosition = true)
        {
            if (request != revision) return;
            pending?.Cancel();
            using var change = new CancellationTokenSource();
            pending = change;
            var token = change.Token;
            try
            {
                if (typing) await Task.Delay(140, token);
                if (token.IsCancellationRequested || request != revision) return;
                string media = kind?.Type ?? "", choice = filter, term = search, sort = order;
                var result = await Task.Run(() => index.Query(media, choice, term, sort, token), token);
                if (token.IsCancellationRequested || request != revision) return;
                matches = result;
                planned = (-1, -1);
                visible = (-1, -1);
                if (resetPosition && controls.Y >= 0 && host.ScrollY > controls.Y + 1)
                    _ = host.ScrollToAsync(0, controls.Y, false);
                Scroll();
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            finally { if (pending == change) pending = null; }
        }

        void Compose()
        {
            generation++;
            var version = generation;
            host.Body.Clear();
            host.Body.Padding = LibraryPadding();
            host.Body.Spacing = layout.Mobile ? 16 : 32;
            var query = Field("Pesquisar...", search);
            var summary = LibrarySummary(query, index.All.Length, platinum, layout);
            var first = Stack(summary);
            first.Spacing = 16;
            if (!layout.Mobile) first.Add(LibraryBanner(layout));
            host.Body.Add(first);
            controls = LibraryFilters(layout, () => { if (version == generation) _ = Refresh(); });
            host.Body.Add(controls);
            slots = [];
            planned = (-1, -1);
            expand = null;
            visible = (-1, -1);
            canvas = new AbsoluteLayout { HeightRequest = 350 };
            canvas.SizeChanged += (_, _) => { if (version == generation) Scroll(); };
            host.Body.Add(canvas);
            if (layout.Mobile) host.Body.Add(LibraryBanner(layout));
            query.TextChanged += (_, args) =>
            {
                if (request != revision || version != generation) return;
                search = args.NewTextValue ?? "";
                _ = Refresh(typing: true);
            };
            if (version == 1 && (kind != null || search.Length > 0 || filter != "Todos" || order != LibraryOrders[0]))
                _ = Refresh(resetPosition: false);
        }

        host.Scrolled += (_, _) => Scroll();
        host.Unloaded += (_, _) =>
        {
            if (request == revision) return;
            pending?.Cancel();
            covers.Stop();
        };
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

    private static View LibrarySummary(Entry query, int itemCount, int platinumCount, LibraryLayout layout)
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
        var platinum = Count("PLATINAS", "\ue373", Color.FromArgb("#ffd700"), platinumCount);
        var total = Count("ITENS", "\ue100", Color.FromArgb("#00a3ff"), itemCount);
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
