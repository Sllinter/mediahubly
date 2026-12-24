using Microsoft.Maui.Controls.Shapes;
using System.Text.Json.Nodes;

namespace MediaHubly;

internal partial class HubPage : ContentPage
{
    private static readonly Color Bg = Color.FromArgb("#07090e");
    private static readonly Color Surface = Color.FromArgb("#12141a");
    private static readonly Color Raised = Color.FromArgb("#1a1d26");
    private static readonly Color Line = Color.FromArgb("#2a2e3b");
    private static readonly Color Cyan = Color.FromArgb("#00E0FF");
    private static readonly Color Muted = Color.FromArgb("#9ca3af");
    private static readonly Color White = Color.FromArgb("#ffffff");
    private readonly Backend api = new();
    private readonly Grid shell = new();
    private sealed class SectionView : ScrollView
    {
        public VerticalStackLayout Body { get; } = new();
        public SectionView() => Content = Body;
    }
    private SectionView scroll = new();
    private VerticalStackLayout body => scroll.Body;
    private readonly VerticalStackLayout updateArea = new() { Spacing = 8 };
    private Button? guestUpdate;
    private AvailableUpdate? update;
    private bool started, signedIn, wide, downloading;
    private int selected, revision;
    public HubPage()
    {
        SafeAreaEdges = SafeAreaEdges.All;
        BackgroundColor = Bg;
        SizeChanged += (_, _) =>
        {
            ResizePage();
        };
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (started) return;
        started = true;
        Content = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center, Spacing = 14, Children = { Brand(), new ActivityIndicator { IsRunning = true, Color = Cyan }, Text("Carregando MediaHubly", 14, Muted) } };
        signedIn = await api.Restore();
        if (signedIn) await Navigate(6);
        else Landing();
        _ = CheckUpdate(false);
    }
    private static Label Text(string text, double size = 14, Color? color = null, bool bold = false) => new()
    {
        Text = text,
        FontSize = size,
        TextColor = color ?? White,
        FontFamily = bold ? "InterBold" : "Inter",
        LineBreakMode = LineBreakMode.WordWrap,
        VerticalTextAlignment = TextAlignment.Center
    };
    private static VerticalStackLayout Stack(params View[] views)
    {
        var stack = new VerticalStackLayout { Spacing = 10 };
        foreach (var view in views) stack.Children.Add(view);
        return stack;
    }
    private static HorizontalStackLayout Row(params View[] views)
    {
        var row = new HorizontalStackLayout { Spacing = 10 };
        foreach (var view in views) row.Children.Add(view);
        return row;
    }
    private static Border Panel(View content, Thickness? padding = null) => new()
    {
        Stroke = Line,
        StrokeThickness = 1,
        BackgroundColor = Surface,
        StrokeShape = new RoundRectangle { CornerRadius = 14 },
        Padding = padding ?? new Thickness(16),
        Content = content
    };
    private static Button Button(string label, Func<Task> action, bool primary = false)
    {
        var button = new Button
        {
            Text = label,
            FontFamily = "InterBold",
            FontSize = 13,
            TextColor = primary ? Bg : White,
            BackgroundColor = primary ? Cyan : Raised,
            CornerRadius = 10,
            MinimumHeightRequest = 42,
            Padding = new Thickness(12, 8)
        };
        button.Clicked += async (_, _) =>
        {
            button.IsEnabled = false;
            try { await action(); }
            catch (Exception e)
            {
                if (Application.Current?.Windows.FirstOrDefault()?.Page is Page page)
                    await (page.Navigation.ModalStack.LastOrDefault() ?? page).DisplayAlertAsync("MediaHubly", e.Message, "OK");
            }
            finally { button.IsEnabled = true; }
        };
        return button;
    }
    private static Entry Field(string hint, string value = "", Keyboard? keyboard = null, bool secret = false) => new()
    {
        Placeholder = hint,
        Text = value,
        Keyboard = keyboard ?? Keyboard.Default,
        IsPassword = secret,
        TextColor = White,
        PlaceholderColor = Muted,
        BackgroundColor = Raised,
        MinimumHeightRequest = 46,
        FontSize = 15
    };
    private static Editor Multiline(string hint, string value = "") => new()
    {
        Placeholder = hint,
        Text = value,
        TextColor = White,
        PlaceholderColor = Muted,
        BackgroundColor = Raised,
        MinimumHeightRequest = 86,
        AutoSize = EditorAutoSizeOption.TextChanges
    };
    private static Picker Pick(string title, IEnumerable<string> values, string value)
    {
        var picker = new Picker { Title = title, TextColor = White, TitleColor = Muted, BackgroundColor = Raised, MinimumHeightRequest = 46, ItemsSource = values.ToList() };
        picker.SelectedItem = value;
        return picker;
    }
    private async Task Navigate(int index)
    {
        selected = index;
        int request = ++revision;
        // WinUI may never complete ScrollToAsync when already at the top.
        // A fresh viewport starts at zero without delaying or clearing the next section.
        scroll = new SectionView();
        ArrangeShell();
        try
        {
            if (account == null)
            {
                var loading = new ActivityIndicator { IsRunning = true, Color = Cyan };
                body.Add(loading);
                var loaded = (await api.Select("profiles", "select=*&id=eq." + api.UserId)).FirstOrDefault();
                if (request != revision) return;
                body.Remove(loading);
                account = loaded ?? new JsonObject();
                ArrangeShell();
            }
            switch (index)
            {
                case 0: await Library(request); break;
                case 1: Discover(); break;
                case 2: await Feed(request); break;

                case 4: await Profile(request); break;
                case 5: Settings(); break;
                case 6: await Dashboard(request); break;
                case 7: await Notifications(request); break;
                case 8: await Posts(request); break;
            }
        }
        catch (Exception e)
        {
            if (request != revision) return;
            body.Clear();
            body.Children.Add(Panel(Stack(Text("Não foi possível carregar esta seção", 16, bold: true), Text(e.Message, 13, Muted), Button("Tentar novamente", () => Navigate(index), true))));
        }
    }
    private async Task CheckUpdate(bool manual)
    {
        try
        {
            update = await Updates.Check();
            RenderUpdateBanner();
            if (manual && update is null) await DisplayAlertAsync("Atualizações", "Você já tem a versão mais recente.", "OK");
        }
        catch (Exception e) { if (manual) await DisplayAlertAsync("Atualizações", e.Message, "OK"); }
    }
    private void RenderUpdateBanner()
    {
        if (guestUpdate != null)
        {
            if (update != null) guestUpdate.Text = $"Atualizar para {update.Version} · Ver novidades";
            guestUpdate.IsVisible = update != null;
        }
        if (!signedIn) return;
        updateArea.Children.Clear();
        updateArea.IsVisible = update != null;
        if (update != null) updateArea.Children.Add(Panel(Stack(Text("Nova versão disponível · " + update.Version, 16, Cyan, true), Button("Atualizar · ver novidades", ShowUpdate, true))));
    }
    private async Task ShowUpdate()
    {
        if (update is null || downloading) return;
        var candidate = update;
        if (!await DisplayAlertAsync("MediaHubly " + candidate.Version, candidate.Notes + "\n\nBaixar e instalar agora?", "Atualizar", "Mais tarde")) return;
        downloading = true;
        var status = Text("Baixando atualização…", 14, Cyan);
        var bar = new ProgressBar { ProgressColor = Cyan };
        var page = new ContentPage { BackgroundColor = Bg, Content = new VerticalStackLayout { Padding = 30, VerticalOptions = LayoutOptions.Center, Children = { Brand(), status, bar } } };
        await Navigation.PushModalAsync(page);
        try
        {
            var file = await Updates.Download(candidate, new Progress<double>(p => { bar.Progress = p; status.Text = $"Baixando atualização… {p:P0}"; }));
            status.Text = "Instalando atualização…";
            await Updates.Install(file);
        }
        catch (Exception e) { await page.DisplayAlertAsync("Atualização", e.Message, "OK"); }
        finally { downloading = false; if (Navigation.ModalStack.Contains(page)) await Navigation.PopModalAsync(); }
    }
    private void Settings()
    {
        Header("Configurações", "Gerencie sua conta e preferências");
        body.Children.Add(Panel(Stack(Text("Atualização do aplicativo", 20, bold: true), Text("Versão instalada · " + Updates.Installed, 14, Muted),
            Button("Verificar atualizações", async () => { await CheckUpdate(true); if (update != null) await ShowUpdate(); }, true))));
        var key = Field("Chave TMDB opcional", Preferences.Default.Get("tmdb.key", ""), secret: true);
        body.Children.Add(Panel(Stack(Text("Integrações", 20, bold: true), Text("Use sua chave TMDB para a busca de filmes.", 14, Muted), key, Button("Salvar", () => { Preferences.Default.Set("tmdb.key", key.Text ?? ""); return Task.CompletedTask; }))));
        body.Children.Add(Panel(Stack(Text("Conta", 20, bold: true), Text(api.Email, 14, Muted), Button("Sair da conta", async () => { await api.Logout(); revision++; account = null; ResetFilters(); profileTab = 0; Landing(); }))));
    }
}
