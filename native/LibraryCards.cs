using Microsoft.Maui.Controls.Shapes;

namespace MediaHubly;

internal partial class HubPage
{
    private static Border LibraryFrame(View content, LibraryLayout layout)
    {
        var card = Panel(content, 0);
        card.StrokeShape = new RoundRectangle { CornerRadius = layout.Small ? 12 : 16 };
        card.Shadow = new Shadow { Brush = Colors.Black, Radius = 8, Offset = new Point(0, 2), Opacity = .2f };
        return card;
    }

    private View ExpandLibrary(LibraryLayout layout)
    {
        var small = layout.Small;
        var plus = Icon("\ue13d", Color.FromArgb("#6b7280"), small ? 24 : 32);
        var disc = Center(Panel(plus, 0));
        disc.HeightRequest = disc.WidthRequest = small ? 48 : 64;
        disc.StrokeThickness = 0;
        disc.StrokeShape = new RoundRectangle { CornerRadius = 32 };
        disc.BackgroundColor = Raised;
        var label = Center(Text("EXPANDIR", small ? 12 : 14, Muted, true));
        var caption = Center(Text("SUA COLEÇÃO", small ? 10 : 12, Muted));
        var content = Stack(disc, label, caption);
        content.Spacing = small ? 10 : 14;
        content.VerticalOptions = LayoutOptions.Center;
        var card = LibraryFrame(content, layout);
        card.StrokeThickness = 2;
        card.StrokeDashArray = new DoubleCollection { 5, 4 };
        card.Stroke = Color.FromArgb("#1f2937");
        Hover(card, over =>
        {
            Tint(card, over ? Color.FromArgb("#151820") : Surface, 200);
            Tint(disc, over ? Cyan : Raised, 200);
            label.TextColor = over ? White : Muted;
            plus.TextColor = over ? Bg : Color.FromArgb("#6b7280");
            card.Stroke = over ? Cyan : Color.FromArgb("#1f2937");
        });
        return Tap(card, () => Go(1));
    }

    private async Task RemoveLibraryWork(Work work)
    {
        if (!await DisplayAlertAsync("Tem certeza?", $"Isso excluirá permanentemente {work.Title} da sua biblioteca.", "Excluir", "Cancelar")) return;
        var request = revision;
        if (string.IsNullOrEmpty(RowId(work.Item))) throw new InvalidOperationException("Não foi possível identificar este item.");
        await api.Delete(work.Media.Table, "id=eq." + RowId(work.Item) + "&" + api.Own);
        if (request == revision) await Navigate(0);
    }

    private sealed class LibraryTile(View root, Action<LibraryEntry<Work>> bind, Action clear)
    {
        public View Root { get; } = root;
        public int Position { get; private set; } = -1;
        private Work? item;

        public void Show(int position, LibraryEntry<Work> entry)
        {
            Position = position;
            if (ReferenceEquals(item, entry.Item)) return;
            item = entry.Item;
            bind(entry);
        }

        public void Hide()
        {
            if (item == null) return;
            item = null;
            Position = -1;
            Root.IsVisible = false;
            clear();
        }
    }

    private LibraryTile LibraryCard(LibraryLayout layout)
    {
        Work work = null!; // Bound before the slot becomes interactive.
        bool small = layout.Small;
        var inset = small ? 8 : 16;
        var frame = new Grid { BackgroundColor = Color.FromArgb("#0d0f14"), IsClippedToBounds = true };
        var icon = Icon("", Color.FromArgb("#374151"), small ? 48 : 64);
        frame.Add(icon);
        var image = new Image { Aspect = Aspect.AspectFill, BackgroundColor = Color.FromArgb("#0d0f14") };
        frame.Add(image);
        var badgeText = Heading("", small ? 8 : 10);
        var badge = Panel(badgeText, new Thickness(small ? 8 : 12, small ? 2 : 4));
        badge.StrokeShape = new RoundRectangle { CornerRadius = 4 };
        badge.Stroke = Color.FromArgb("#374151");
        badge.HorizontalOptions = badge.VerticalOptions = LayoutOptions.Start;
        badge.Margin = inset;
        frame.Add(badge);
        var score = Text("", small ? 10 : 12, White, true);
        var row = Row(Text("★", small ? 10 : 12, Color.FromArgb("#ffd700")), score);
        row.Spacing = 4;
        var rating = Panel(row, new Thickness(small ? 6 : 8, small ? 2 : 4));
        rating.Stroke = Color.FromArgb("#1affffff");
        rating.StrokeShape = new RoundRectangle { CornerRadius = 8 };
        rating.BackgroundColor = Color.FromArgb("#e6000000");
        rating.HorizontalOptions = LayoutOptions.End;
        rating.VerticalOptions = LayoutOptions.End;
        rating.Margin = inset;
        frame.Add(rating);

        Task Open()
        {
            Details(work);
            return Task.CompletedTask;
        }
        var title = Heading("", small ? 14 : 16);
        title.LineBreakMode = LineBreakMode.TailTruncation;
        title.MaxLines = 2;
        var year = OneLine("", small ? 9 : 10, Color.FromArgb("#858d9c"), true);
        var footer = Stack(title, year);
        footer.Padding = small ? 12 : 20;
        footer.Spacing = 6;
        var root = new Grid { RowDefinitions = { new(GridLength.Star), new(small ? 80 : 104) } };
        root.Add(frame);
        root.Add(footer, 0, 1);
        var card = LibraryFrame(root, layout);
        var open = Link("", Open);
        open.VerticalOptions = open.HorizontalOptions = LayoutOptions.Fill;
        open.BackgroundColor = Colors.Transparent;
        Label? mediaIcon = null;
        Button? menu = null;
        Action? resetHover = null;
        root.Add(open);
        Grid.SetRowSpan(open, 2);
        open.Pressed += (_, _) => _ = card.ScaleToAsync(.98, 85, Easing.CubicOut);
        open.Released += (_, _) => _ = card.ScaleToAsync(1, 145, Easing.CubicOut);

        bool useMenu = layout.Mobile || DeviceInfo.Current.Platform == DevicePlatform.Android;
        if (!useMenu)
        {
            mediaIcon = Icon("", White, 16);
            var type = Panel(mediaIcon, 0);
            type.WidthRequest = type.HeightRequest = 32;
            type.StrokeShape = new RoundRectangle { CornerRadius = 16 };
            type.BackgroundColor = Color.FromArgb("#cc000000");
            type.Stroke = Color.FromArgb("#1affffff");
            type.HorizontalOptions = LayoutOptions.End;
            type.VerticalOptions = LayoutOptions.Start;
            type.Margin = inset;
            frame.Add(type);
        }

        if (useMenu)
        {
            menu = IconAction("\ue0b6", "Opções", async () =>
            {
                var target = work;
                var action = await DisplayActionSheetAsync(target.Title, "Cancelar", "Excluir", "Editar");
                if (action == "Editar") Edit(target);
                if (action == "Excluir") await RemoveLibraryWork(target);
            }, White);
            menu.BackgroundColor = Color.FromArgb("#bb000000");
            menu.HeightRequest = menu.WidthRequest = 44;
            menu.CornerRadius = 22;
            menu.Margin = 8;
            menu.HorizontalOptions = LayoutOptions.End;
            menu.VerticalOptions = LayoutOptions.Start;
            PressEffect(menu);
            root.Add(menu);
        }
        else
        {
            // Most cards pass through the viewport without any pointer interaction.
            BoxView? shade = null;
            VerticalStackLayout? actions = null;
            Button? edit = null, remove = null;
            int transition = 0;
            void CreateOverlay()
            {
                shade = new BoxView { Color = Color.FromArgb("#cc000000"), Opacity = 0, InputTransparent = true };
                root.Add(shade);
                edit = LibraryAction("EDITAR", () => { Edit(work); return Task.CompletedTask; }, false);
                remove = LibraryAction("EXCLUIR", () => RemoveLibraryWork(work), true);
                edit.ImageSource = new FontImageSource { FontFamily = "Lucide", Size = 15, Glyph = "\ue1f9", Color = White };
                remove.ImageSource = new FontImageSource { FontFamily = "Lucide", Size = 15, Glyph = "\ue18e", Color = Coral };
                actions = Center(Stack(edit, remove));
                actions.Spacing = 12;
                actions.WidthRequest = 128;
                actions.VerticalOptions = LayoutOptions.Center;
                actions.Opacity = 0;
                root.Add(actions);
                edit.Unfocused += Blur;
                remove.Unfocused += Blur;
            }
            resetHover = () =>
            {
                if (actions == null || shade == null) return;
                ++transition;
                actions.CancelAnimations();
                shade.CancelAnimations();
                shade.Opacity = actions.Opacity = 0;
                actions.IsVisible = false;
                title.TextColor = White;
            };
            async void Reveal(bool over)
            {
                if (over && actions == null) CreateOverlay();
                if (actions == null || shade == null) return;
                int version = ++transition;
                title.TextColor = over ? Cyan : White;
                if (over) actions.IsVisible = true;
                actions.InputTransparent = !over;
                _ = shade.FadeToAsync(over ? 1 : 0, 200, Easing.CubicOut);
                await actions.FadeToAsync(over ? 1 : 0, 200, Easing.CubicOut);
                if (!over && version == transition) actions.IsVisible = false;
            }
            Hover(card, Reveal);
            open.Focused += (_, _) => Reveal(true);
            void Blur(object? sender, FocusEventArgs args) => Dispatcher.Dispatch(() =>
            {
                if (edit?.IsFocused != true && remove?.IsFocused != true && !open.IsFocused) Reveal(false);
            });
            open.Unfocused += Blur;
        }

        void Clear()
        {
            resetHover?.Invoke();
            image.Source = null;
            if (card.Scale != 1) { card.CancelAnimations(); card.Scale = 1; }
        }

        void Bind(LibraryEntry<Work> entry)
        {
            Clear();
            work = entry.Item;
            title.Text = entry.Title.ToUpperInvariant();
            year.Text = entry.Added != DateTime.MinValue ? entry.Added.Year.ToString() : Value(work.Item, "year");
            SemanticProperties.SetDescription(open, "Abrir " + entry.Title);
            if (menu != null) SemanticProperties.SetDescription(menu, "Opções de " + entry.Title);
            if (mediaIcon != null) mediaIcon.Text = work.Media.Icon;
            icon.Text = work.Media.Icon;
            rating.IsVisible = entry.Rating > 0;
            score.Text = entry.Rating > 0 ? $"{entry.Rating:0.##}/10" : "";
            var status = entry.Badge;
            badgeText.Text = status;
            badge.IsVisible = status.Length > 0;
            badgeText.TextColor = status is "PAUSADO" or "PLATINADO" ? Bg : White;
            badge.StrokeThickness = status == "WISHLIST" ? 1 : 0;
            badge.BackgroundColor = Color.FromArgb(status switch
            {
                "FINALIZADO" or "ZERADO" or "ASSISTIDO" or "LIDO" => "#22c55e",
                "JOGANDO" or "ASSISTINDO" or "LENDO" => "#00a3ff",
                "PAUSADO" => "#ff9900", "ABANDONADO" => "#ef4444",
                "PLATINADO" => "#ffd700", "WISHLIST" => "#1a1d26", _ => "#6b7280"
            });
            string url = Value(work.Item, "image_url", Value(work.Item, "image", work.Cover));
            if (Uri.TryCreate(LibraryRules.Thumbnail(url), UriKind.Absolute, out var uri) && uri.Scheme == "https")
                image.Source = new UriImageSource { Uri = uri, CachingEnabled = true, CacheValidity = TimeSpan.FromDays(7) };
            image.IsVisible = image.Source != null;
        }
        return new LibraryTile(card, Bind, Clear);
    }
}
