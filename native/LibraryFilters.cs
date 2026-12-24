using Microsoft.Maui.Controls.Shapes;

namespace MediaHubly;

internal partial class HubPage
{
    private static void PressEffect(Button button)
    {
        button.Pressed += (_, _) => _ = button.ScaleToAsync(.965, 85, Easing.CubicOut);
        button.Released += (_, _) => _ = button.ScaleToAsync(1, 145, Easing.CubicOut);
    }

    private static void Hover(View view, Action<bool> change)
    {
        var pointer = new PointerGestureRecognizer();
        pointer.PointerEntered += (_, _) => change(true);
        pointer.PointerExited += (_, _) => change(false);
        view.GestureRecognizers.Add(pointer);
    }

    private static void Tint(VisualElement view, Color to, uint duration = 160)
    {
        var from = view.BackgroundColor ?? Colors.Transparent;
        view.AbortAnimation("LibraryTint");
        new Animation(t => view.BackgroundColor = new Color(
            from.Red + (float)t * (to.Red - from.Red), from.Green + (float)t * (to.Green - from.Green),
            from.Blue + (float)t * (to.Blue - from.Blue), from.Alpha + (float)t * (to.Alpha - from.Alpha)))
            .Commit(view, "LibraryTint", 16, duration, Easing.CubicOut);
    }

    private static Button LibraryAction(string label, Func<Task> action, bool danger)
    {
        var b = Button(label, action);
        var idle = Color.FromArgb(danger ? "#1aef4444" : "#1affffff");
        var accent = Color.FromArgb(danger ? "#ef4444" : "#ffffff");
        b.TextColor = accent;
        b.BackgroundColor = idle;
        b.BorderWidth = 1;
        b.BorderColor = Color.FromArgb(danger ? "#33ef4444" : "#33ffffff");
        b.FontSize = 12;
        b.CornerRadius = 20;
        b.MinimumHeightRequest = b.HeightRequest = 40;
        PressEffect(b);
        Hover(b, over =>
        {
            Tint(b, over ? danger ? Color.FromArgb("#dc2626") : White : idle);
            b.TextColor = over ? danger ? White : Colors.Black : accent;
        });
        return b;
    }

    private static View LibraryPicker(string[] options, int selectedIndex, Action<int> onPick, bool sorting = false)
    {
        var picker = new Picker
        {
            ItemsSource = options, SelectedIndex = Math.Max(0, selectedIndex), TextColor = White,
            FontFamily = "InterBold", FontSize = sorting ? 12 : 14, BackgroundColor = Colors.Transparent,
            HeightRequest = sorting ? 40 : 48
        };
        picker.SelectedIndexChanged += (_, _) =>
        {
            int i = picker.SelectedIndex;
            if (i >= 0 && i < options.Length) onPick(i);
        };
        var box = Panel(picker, new Thickness(8, 0));
        box.StrokeShape = new RoundRectangle { CornerRadius = sorting ? 8 : 12 };
        Hover(box, over => box.Stroke = over ? Muted : Line);
        return box;
    }

    private VerticalStackLayout LibraryFilters(LibraryLayout layout, Action refresh)
    {
        var controls = Stack();
        controls.Spacing = 12;
        if (layout.Mobile)
        {
            controls.ZIndex = 2;
            controls.Padding = new Thickness(0, 8);
            controls.BackgroundColor = Color.FromArgb("#f207090e");
        }
        var types = Categories.Cast<MediaKind?>().Prepend(null).ToArray();
        var statusArea = new ContentView();
        void Statuses()
        {
            string[] options = ["Todos", .. kind?.Statuses ?? ["Wishlist", "Jogando", "Assistindo", "Lendo", "Finalizado", "Pausado", "Abandonado", "Platinado"]];
            if (layout.Mobile)
            {
                statusArea.Content = LibraryPicker(options.Select(x => x.ToUpperInvariant()).ToArray(),
                    Array.IndexOf(options, filter), i => { filter = options[i]; refresh(); });
                return;
            }
            var strip = Row();
            strip.Spacing = 8;
            strip.Padding = new Thickness(6, 5);
            var pills = new List<(Button Button, string Value, FontImageSource Icon)>();
            void Paint(bool animate)
            {
                foreach (var (button, value, icon) in pills)
                {
                    bool current = filter == value;
                    var color = current ? White : Colors.Transparent;
                    button.TextColor = icon.Color = current ? Colors.Black : Color.FromArgb("#818998");
                    button.BorderColor = current ? White : Color.FromArgb("#1f2937");
                    if (current) button.Shadow = new Shadow { Brush = White, Radius = 15, Opacity = .25f, Offset = new Point(0, 0) };
                    else button.ClearValue(VisualElement.ShadowProperty);
                    if (animate)
                    {
                        Tint(button, color, 300);
                        _ = button.ScaleToAsync(current ? 1.05 : 1, 300, Easing.CubicOut);
                    }
                    else { button.BackgroundColor = color; button.Scale = current ? 1.05 : 1; }
                }
            }
            foreach (var value in options)
            {
                var glyph = value switch
                {
                    "Todos" => "\ue529", "Jogando" => "\ue0df", "Assistindo" => "\ue195", "Lendo" => "\ue05f",
                    "Pausado" => "\ue07f", "Abandonado" => "\ue084", "Finalizado" => "\ue226", "Platinado" => "\ue373", _ => "\ue0f2"
                };
                var icon = new FontImageSource { FontFamily = "Lucide", Glyph = glyph, Size = 14 };
                var b = Link(value.ToUpperInvariant(), () =>
                {
                    if (filter != value) { filter = value; Paint(true); refresh(); }
                    return Task.CompletedTask;
                }, Muted, 12);
                b.ImageSource = icon;
                b.ContentLayout = new(Microsoft.Maui.Controls.Button.ButtonContentLayout.ImagePosition.Left, 8);
                b.Padding = new Thickness(24, 0);
                b.HeightRequest = 38;
                b.BorderWidth = 1;
                b.CornerRadius = 20;
                Hover(b, over =>
                {
                    if (filter == value) return;
                    b.BorderColor = Color.FromArgb(over ? "#4b5563" : "#1f2937");
                    b.TextColor = icon.Color = over ? White : Color.FromArgb("#818998");
                });
                pills.Add((b, value, icon));
                strip.Add(b);
            }
            Paint(false);
            statusArea.Content = new ScrollView { Orientation = ScrollOrientation.Horizontal, Content = strip };
        }

        void SelectType(int index)
        {
            kind = types[index];
            filter = "Todos";
            Statuses();
            refresh();
        }
        Statuses();
        var add = Button("ADICIONAR NOVO ITEM", () => Go(1), true);
        add.ImageSource = new FontImageSource { FontFamily = "Lucide", Glyph = "\ue13d", Size = 20, Color = Bg };
        add.ContentLayout = new(Microsoft.Maui.Controls.Button.ButtonContentLayout.ImagePosition.Left, 8);
        add.HeightRequest = 48;
        add.FontFamily = "Black";
        add.CornerRadius = layout.Mobile ? 12 : 24;
        add.Padding = new Thickness(layout.Mobile ? 12 : 32, 0);
        PressEffect(add);
        Hover(add, over => Tint(add, over ? Color.FromArgb("#00c2dd") : Cyan));
        var sort = LibraryPicker(LibraryOrders, Array.IndexOf(LibraryOrders, order), i => { order = LibraryOrders[i]; refresh(); }, true);
        var label = Text("FILTRAR", layout.Mobile ? 10 : 12, Muted, true);
        var sortBox = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new(GridLength.Auto), new(layout.Mobile ? GridLength.Star : new GridLength(180)) } };
        sortBox.Add(label);
        sortBox.Add(sort, 1);
        sortBox.VerticalOptions = LayoutOptions.Center;
        if (layout.Mobile)
        {
            controls.Add(LibraryPicker(types.Select(t => t?.Label.ToUpperInvariant() ?? "TODOS").ToArray(), Array.IndexOf(types, kind), SelectType));
            controls.Add(statusArea);
            controls.Add(sortBox);
            controls.Add(add);
        }
        else
        {
            var tabs = LibraryTabs(types, SelectType);
            statusArea.Margin = new Thickness(24, 0, 0, 0);
            if (layout.Inline)
            {
                tabs.Margin = new Thickness(24, 0, 0, 0);
                var top = Pair(tabs, add);
                top.ColumnSpacing = 24;
                controls.Add(top);
                controls.Add(Pair(statusArea, sortBox));
            }
            else
            {
                controls.Add(tabs);
                controls.Add(add);
                controls.Add(statusArea);
                sortBox.HorizontalOptions = LayoutOptions.End;
                controls.Add(sortBox);
            }
        }
        return controls;
    }

    private View LibraryTabs(MediaKind?[] types, Action<int> select)
    {
        const int width = 121;
        var track = new Grid { WidthRequest = types.Length * width, HeightRequest = 40 };
        var marker = Panel(new Grid(), 0);
        marker.BackgroundColor = Color.FromArgb("#1a00e0ff");
        marker.Stroke = Color.FromArgb("#4d00e0ff");
        marker.StrokeShape = new RoundRectangle { CornerRadius = 20 };
        marker.WidthRequest = width;
        marker.HorizontalOptions = LayoutOptions.Start;
        marker.TranslationX = Math.Max(0, Array.IndexOf(types, kind)) * width;
        marker.InputTransparent = true;
        track.Add(marker);
        var row = Row();
        row.Spacing = 0;
        var tabs = new List<(Button Tab, FontImageSource Icon)>();
        for (int i = 0; i < types.Length; i++)
        {
            int index = i;
            var media = types[i];
            var color = media == kind ? Cyan : Muted;
            var icon = new FontImageSource { FontFamily = "Lucide", Glyph = media?.Icon ?? "\ue529", Color = color, Size = 16 };
            var tab = Link(media?.Label.ToUpperInvariant() ?? "TODOS", () =>
            {
                _ = marker.TranslateToAsync(index * width, 0, 380, CategorySpring);
                for (int j = 0; j < tabs.Count; j++)
                    tabs[j].Tab.TextColor = tabs[j].Icon.Color = j == index ? Cyan : Muted;
                select(index);
                return Task.CompletedTask;
            }, color, 12);
            tab.WidthRequest = width;
            tab.HeightRequest = 40;
            tab.CornerRadius = 20;
            tab.ImageSource = icon;
            tab.ContentLayout = new(Microsoft.Maui.Controls.Button.ButtonContentLayout.ImagePosition.Left, 8);
            PressEffect(tab);
            Hover(tab, over => tab.TextColor = icon.Color = media == kind ? Cyan : over ? White : Muted);
            tabs.Add((tab, icon));
            row.Add(tab);
        }
        track.Add(row);
        var group = Panel(track, 4);
        group.HorizontalOptions = LayoutOptions.Start;
        group.StrokeShape = new RoundRectangle { CornerRadius = 25 };
        return group;
    }

    // Unit-mass spring used by the site's category marker (stiffness 300, damping 30).
    private static readonly Easing CategorySpring = new(t =>
    {
        var seconds = .38 * t;
        var angle = Math.Sqrt(75) * seconds;
        return t >= 1 ? 1 : 1 - Math.Exp(-15 * seconds) * (Math.Cos(angle) + Math.Sqrt(3) * Math.Sin(angle));
    });
}
