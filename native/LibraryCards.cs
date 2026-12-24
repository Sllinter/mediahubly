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

    private View LibraryCard(Work work, LibraryLayout layout)
    {
        bool small = layout.Small;
        var inset = small ? 8 : 16;
        var frame = new Grid { BackgroundColor = Color.FromArgb("#0d0f14"), IsClippedToBounds = true };
        var icon = Icon(work.Media.Icon, Color.FromArgb("#374151"), small ? 48 : 64);
        frame.Add(icon);
        string source = Value(work.Item, "image_url", Value(work.Item, "image", work.Cover));
        if (Uri.TryCreate(source, UriKind.Absolute, out var uri) && uri.Scheme == "https")
        {
            var image = new Image
            {
                Source = new UriImageSource { Uri = uri, CachingEnabled = true, CacheValidity = TimeSpan.FromDays(7) },
                Aspect = Aspect.AspectFill, BackgroundColor = Color.FromArgb("#0d0f14")
            };
            frame.Add(image);
        }

        var status = LibraryRules.Badge(work.Status);
        var badge = StatusTag(System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(status.ToLowerInvariant()));
        badge.IsVisible = status.Length > 0;
        badge.Margin = inset;
        badge.Padding = new Thickness(small ? 8 : 12, small ? 2 : 4);
        if (badge.Content is Label text) { text.FontFamily = "Black"; text.FontSize = small ? 8 : 10; }
        if (status == "WISHLIST")
        {
            badge.BackgroundColor = Raised;
            badge.StrokeThickness = 1;
            badge.Stroke = Color.FromArgb("#374151");
        }
        frame.Add(badge);
        if (work.Rating > 0)
        {
            var row = Row(Text("★", small ? 10 : 12, Color.FromArgb("#ffd700")), Text($"{work.Rating:0.##}/10", small ? 10 : 12, White, true));
            row.Spacing = 4;
            var rating = Panel(row, new Thickness(small ? 6 : 8, small ? 2 : 4));
            rating.Stroke = Color.FromArgb("#1affffff");
            rating.StrokeShape = new RoundRectangle { CornerRadius = 8 };
            rating.BackgroundColor = Color.FromArgb("#e6000000");
            rating.HorizontalOptions = rating.VerticalOptions = LayoutOptions.End;
            rating.Margin = inset;
            frame.Add(rating);
        }

        Task Open()
        {
            Details(work);
            return Task.CompletedTask;
        }
        var title = Heading(work.Title.ToUpperInvariant(), small ? 14 : 16);
        title.LineBreakMode = LineBreakMode.TailTruncation;
        title.MaxLines = 2;
        var year = work.Added != DateTime.MinValue ? work.Added.Year.ToString() : Value(work.Item, "year");
        var footer = Stack(title, OneLine(year, small ? 9 : 10, Color.FromArgb("#858d9c"), true));
        footer.Padding = small ? 12 : 20;
        footer.Spacing = 6;
        var root = new Grid { RowDefinitions = { new(GridLength.Star), new(small ? 80 : 104) } };
        root.Add(frame);
        root.Add(footer, 0, 1);
        var card = LibraryFrame(root, layout);
        var open = Link("", Open);
        open.VerticalOptions = open.HorizontalOptions = LayoutOptions.Fill;
        open.BackgroundColor = Colors.Transparent;
        SemanticProperties.SetDescription(open, $"Abrir {work.Title}");
        root.Add(open);
        Grid.SetRowSpan(open, 2);
        open.Pressed += (_, _) => _ = card.ScaleToAsync(.98, 85, Easing.CubicOut);
        open.Released += (_, _) => _ = card.ScaleToAsync(1, 145, Easing.CubicOut);

        bool useMenu = layout.Mobile || DeviceInfo.Current.Platform == DevicePlatform.Android;
        if (!useMenu)
        {
            var type = Panel(Icon(work.Media.Icon, White, 16), 0);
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
            var menu = IconAction("\ue0b6", "Opções de " + work.Title, async () =>
            {
                var action = await DisplayActionSheetAsync(work.Title, "Cancelar", "Excluir", "Editar");
                if (action == "Editar") Edit(work);
                if (action == "Excluir") await RemoveLibraryWork(work);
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
            var shade = new BoxView { Color = Color.FromArgb("#cc000000"), Opacity = 0, InputTransparent = true };
            root.Add(shade);
            var edit = LibraryAction("EDITAR", () => { Edit(work); return Task.CompletedTask; }, false);
            var remove = LibraryAction("EXCLUIR", () => RemoveLibraryWork(work), true);
            edit.ImageSource = new FontImageSource { FontFamily = "Lucide", Size = 15, Glyph = "\ue1f9", Color = White };
            remove.ImageSource = new FontImageSource { FontFamily = "Lucide", Size = 15, Glyph = "\ue18e", Color = Coral };
            var actions = Center(Stack(edit, remove));
            actions.Spacing = 12;
            actions.WidthRequest = 128;
            actions.VerticalOptions = LayoutOptions.Center;
            actions.IsVisible = false;
            actions.Opacity = 0;
            root.Add(actions);
            int transition = 0;
            async void Reveal(bool over)
            {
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
                if (!edit.IsFocused && !remove.IsFocused && !open.IsFocused) Reveal(false);
            });
            open.Unfocused += Blur;
            edit.Unfocused += Blur;
            remove.Unfocused += Blur;
        }
        return card;
    }
}
