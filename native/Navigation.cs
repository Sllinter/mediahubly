using System.Text.Json.Nodes;
using Microsoft.Maui.Controls.Shapes;

namespace MediaHubly;

internal partial class HubPage
{
    private static readonly Color Blue = Color.FromArgb("#327cff");
    private static readonly Color Yellow = Color.FromArgb("#f6c453");
    private static readonly Color Coral = Color.FromArgb("#ff6b5f");
    private static readonly Color Ink = Color.FromArgb("#182640");
    private static readonly MediaKind[] Categories = [MediaKind.All[3], MediaKind.All[0], MediaKind.All[1], MediaKind.All[2]];
    private JsonObject? account;
    private bool showingLanding, compact;
    private string DisplayName => Optional(Value(account, "name")) ?? api.Email.Split('@')[0];
    private double PageWidth => Width > 0 ? Width : DeviceDisplay.MainDisplayInfo.Width / DeviceDisplay.MainDisplayInfo.Density;
    private static Label Heading(string content, double size = 22, Color? color = null)
    {
        var label = Text(content, size, color, true);
        label.FontFamily = "Black";
        return label;
    }
    private static T Center<T>(T view) where T : View
    {
        view.HorizontalOptions = LayoutOptions.Center;
        if (view is Label label) label.HorizontalTextAlignment = TextAlignment.Center;
        return view;
    }
    private static LinearGradientBrush Gradient(params string[] colors)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        for (int i = 0; i < colors.Length; i++) brush.GradientStops.Add(new GradientStop(Color.FromArgb(colors[i]), (float)i / (colors.Length - 1)));
        return brush;
    }
    private static Label Icon(string glyph, Color? color = null, double size = 20) => new()
    {
        Text = glyph,
        FontFamily = "Lucide",
        FontSize = size,
        TextColor = color ?? Cyan,
        HorizontalTextAlignment = TextAlignment.Center,
        VerticalTextAlignment = TextAlignment.Center
    };
    private static Button Link(string label, Func<Task> action, Color? color = null, double size = 13)
    {
        var button = Button(label, action);
        button.BackgroundColor = Colors.Transparent;
        button.TextColor = color ?? Muted;
        button.FontSize = size;
        button.Padding = new Thickness(6, 3);
        button.MinimumHeightRequest = 32;
        button.MinimumWidthRequest = 30;
        return button;
    }
    private static Button IconAction(string symbol, string title, Func<Task> action, Color? color = null)
    {
        var button = Link(symbol, action, color, 20);
        button.FontFamily = "Lucide";
        button.HeightRequest = button.WidthRequest = 40;
        SemanticProperties.SetDescription(button, title);
        ToolTipProperties.SetText(button, title);
        return button;
    }
    private static Button Tab(string text, string glyph, bool active, Func<Task> action, bool mobile = false)
    {
        var button = Link(text, action, active ? Cyan : Muted, mobile ? 10 : 12);
        button.BackgroundColor = active ? Color.FromArgb("#0B232D") : Colors.Transparent;
        button.Padding = mobile ? 0 : new Thickness(14, 8);
        button.MinimumHeightRequest = mobile ? 56 : 40;
        button.CharacterSpacing = mobile ? 0 : .6;
        if (glyph != "")
            button.ImageSource = new FontImageSource { FontFamily = "Lucide", Glyph = glyph, Size = mobile ? 19 : 16, Color = button.TextColor };
        if (mobile) button.ContentLayout = new Microsoft.Maui.Controls.Button.ButtonContentLayout(Microsoft.Maui.Controls.Button.ButtonContentLayout.ImagePosition.Top, 5);
        return button;
    }
    private static Grid Columns(int count, IEnumerable<View> items, double spacing = 12)
    {
        var grid = new Grid { RowSpacing = spacing, ColumnSpacing = spacing };
        for (int i = 0; i < count; i++) grid.ColumnDefinitions.Add(new(GridLength.Star));
        int index = 0;
        foreach (var item in items)
        {
            if (index % count == 0) grid.RowDefinitions.Add(new(GridLength.Auto));
            grid.Add(item, index % count, index / count);
            index++;
        }
        return grid;
    }
    private static T Tap<T>(T view, Func<Task> action) where T : View
    {
        var gesture = new TapGestureRecognizer();
        gesture.Tapped += async (_, _) =>
        {
            if (!view.IsEnabled) return;
            view.IsEnabled = false;
            try { await action(); }
            catch (Exception e)
            {
                if (Application.Current?.Windows.FirstOrDefault()?.Page is Page page)
                    await (page.Navigation.ModalStack.LastOrDefault() ?? page).DisplayAlertAsync("MediaHubly", e.Message, "OK");
            }
            finally { view.IsEnabled = true; }
        };
        view.GestureRecognizers.Add(gesture);
        return view;
    }
    private static View Brand(bool small = false)
    {
        var stripes = new HorizontalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center };
        foreach (int height in new[] { 20, 14, 18, 11 })
            stripes.Add(new BoxView { HeightRequest = height, WidthRequest = 2.3, Color = White, CornerRadius = 1, Rotation = height is 14 or 18 ? -16 : 0, VerticalOptions = LayoutOptions.Center });
        var logo = Panel(stripes, 0);
        logo.BackgroundColor = Blue;
        logo.Rotation = -2;
        logo.WidthRequest = logo.HeightRequest = 35;
        logo.StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(10, 12, 9, 13) };
        logo.VerticalOptions = LayoutOptions.Center;
        var word = Row(Heading("Media", small ? 18 : 22), Heading("Hubly", small ? 18 : 22, Blue));
        word.Spacing = 0;
        var brand = Row(logo, word);
        brand.VerticalOptions = LayoutOptions.Center;
        return brand;
    }
    private static View SearchBox(Entry query, string glyph = "\ue151", View? action = null, int radius = 24)
    {
        query.BackgroundColor = Colors.Transparent;
        var row = new Grid { ColumnDefinitions = { new(32), new(GridLength.Star), new(GridLength.Auto) } };
        row.Add(Icon(glyph, Muted, 18));
        row.Add(query, 1);
        if (action != null) row.Add(action, 2);
        var box = Panel(row, new Thickness(9, 0, 6, 0));
        box.StrokeShape = new RoundRectangle { CornerRadius = radius };
        query.Focused += (_, _) => box.Stroke = Cyan;
        query.Unfocused += (_, _) => box.Stroke = Line;
        return box;
    }
    private void ResizePage()
    {
        if (showingLanding && compact != (PageWidth < 900)) Landing();
        else if (signedIn && wide != (PageWidth >= 1024))
        {
            if (selected is 4 or 6) _ = Navigate(selected);
            else ArrangeShell();
        }
    }
    private void ArrangeShell()
    {
        wide = PageWidth >= 1024;
        body.Padding = selected == 0 ? LibraryPadding() : wide ? new Thickness(32, 30, 32, 64) : new Thickness(14, 18, 14, 36);
        body.Spacing = selected == 0 ? (PageWidth < 768 ? 16 : 32) : wide ? 26 : 16;
        body.MaximumWidthRequest = selected switch { 2 or 8 => 700, 5 or 7 => 860, 0 => 1920, _ => 1600 };
        shell.Clear();
        shell.RowDefinitions = new() { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) };
        var top = new Grid { Padding = new Thickness(wide ? 44 : 14, 0), HeightRequest = wide ? 80 : 62, BackgroundColor = Bg, ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto), new(GridLength.Star) } };
        var logo = Tap(Brand(!wide), () => Navigate(6));
        logo.HorizontalOptions = LayoutOptions.Start;
        top.Add(logo);
        if (wide)
        {
            var tabs = Row();
            foreach (var (label, index) in new[] { ("EXPLORAR", 1), ("FEED", 2), ("PAINEL", 6), ("BIBLIOTECA", 0) })
                tabs.Add(Tab(label, "", selected == index || index == 2 && selected == 8, () => Go(index)));
            tabs.VerticalOptions = LayoutOptions.Center;
            top.Add(tabs, 1);
        }
        var actions = Row(IconAction("\ue059", "Notificações", () => Navigate(7)));
        actions.Spacing = wide ? 12 : 4;
        actions.VerticalOptions = LayoutOptions.Center;
        actions.HorizontalOptions = LayoutOptions.End;
        if (wide)
        {
            actions.Add(new BoxView { WidthRequest = 1, Color = Line, HeightRequest = 32 });
            var who = Stack(OneLine(DisplayName, 14, White, true), OneLine(Value(account, "search_id", api.Email), 10, Muted));
            who.MaximumWidthRequest = 110;
            who.Spacing = 2;
            actions.Add(Tap(who, () => Go(4)));
        }
        actions.Add(Tap(Avatar(account, 39), () => Go(4)));
        if (wide) actions.Add(IconAction("\ue154", "Configurações", () => Navigate(5)));
        top.Add(actions, 2);
        shell.Add(top);
        shell.Add(updateArea, 0, 1);
        RenderUpdateBanner();
        shell.Add(scroll, 0, 2);
        if (!wide)
        {
            var tabs = new[] { ("Painel", "\ue1c1", 6), ("Feed", "\ue14a", 2), ("Explorar", "\ue09b", 1), ("Biblio", "\ue100", 0), ("Config", "\ue154", 5) };
            var bottom = Columns(5, tabs.Select(t => Tab(t.Item1, t.Item2, selected == t.Item3, () => Go(t.Item3), true)), 2);
            bottom.Padding = new Thickness(5, 4);
            bottom.BackgroundColor = Bg;
            shell.Add(bottom, 0, 3);
        }
        if (Content != shell) Content = shell;
    }
    private Task Go(int index)
    {
        if (index == 1) { exploring = null; searchingPeople = false; }
        if (index == 0) { kind = null; ResetFilters(); }
        if (index == 4) profileTab = 0;
        return Navigate(index);
    }
    private void Header(string title, string subtitle)
    {
        var header = Stack(Heading(title, wide ? 30 : 24), Text(subtitle, 14, Muted));
        header.Spacing = 5;
        body.Add(header);
    }
    protected override bool OnBackButtonPressed()
    {
        if (!signedIn && !showingLanding) { Landing(); return true; }
        if (signedIn && selected != 6)
        {
            _ = Go(selected == 1 && (exploring != null || searchingPeople) ? 1 : 6);
            return true;
        }
        return base.OnBackButtonPressed();
    }
}
