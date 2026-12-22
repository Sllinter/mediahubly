using Microsoft.Maui.Controls.Shapes;
using System.Text.Json.Nodes;

namespace MediaHubly;

internal partial class HubPage : ContentPage
{
    private static readonly Color Bg = Color.FromArgb("#0A1320");
    private static readonly Color Surface = Color.FromArgb("#131D30");
    private static readonly Color Raised = Color.FromArgb("#1B2B42");
    private static readonly Color Line = Color.FromArgb("#263C54");
    private static readonly Color Cyan = Color.FromArgb("#00D9F8");
    private static readonly Color Muted = Color.FromArgb("#A0AEC0");
    private static readonly Color White = Color.FromArgb("#F4F7FB");
    private readonly Backend api = new();
    private readonly Grid shell = new();
    private readonly VerticalStackLayout body = new() { Spacing = 18, Padding = new Thickness(20, 24) };
    private readonly ScrollView scroll;
    private readonly VerticalStackLayout updateArea = new() { Spacing = 8 };
    private AvailableUpdate? update;
    private bool started, signedIn, wide, downloading;
    private int selected, revision;
    private static readonly string[] nav = ["Biblioteca", "Descobrir", "Feed", "Listas", "Perfil", "Ajustes"];
    private static readonly string[] icons = ["\ue100", "\ue09b", "\ue40d", "\ue2e2", "\ue468", "\ue154"];

    private static FontImageSource Glyph(string icon, bool active) => new() { FontFamily = "Lucide", Glyph = icon, Color = active ? Bg : Cyan, Size = 19 };
    public HubPage()
    {
        BackgroundColor = Bg;
        scroll = new ScrollView { Content = body };
        SizeChanged += (_, _) =>
        {
            if (signedIn && (Width >= 800) != wide) ArrangeShell();
        };
    }
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (started) return;
        started = true;
        Content = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, HorizontalOptions = LayoutOptions.Center, Spacing = 14, Children = { Brand(), new ActivityIndicator { IsRunning = true, Color = Cyan }, Text("Carregando MediaHubly", 14, Muted) } };
        signedIn = await api.Restore();
        if (signedIn) await Navigate(0);
        else Auth();
        _ = CheckUpdate(false);
    }
    private static Label Text(string text, double size = 14, Color? color = null, bool bold = false) => new()
    {
        Text = text,
        FontSize = size,
        TextColor = color ?? White,
        FontFamily = bold ? "OpenSansSemibold" : "OpenSansRegular",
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
            FontFamily = "OpenSansSemibold",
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
    private static View Brand()
    {
        var logo = new Border { BackgroundColor = Color.FromArgb("#0891B2"), StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = 12 }, WidthRequest = 38, HeightRequest = 38, Content = new Label { Text = "☰", FontSize = 22, FontAttributes = FontAttributes.Bold, TextColor = Colors.White, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center } };
        var name = new Label { FontSize = 22, FontFamily = "OpenSansSemibold", VerticalTextAlignment = TextAlignment.Center, FormattedText = new FormattedString { Spans = { new Span { Text = "Media", TextColor = White }, new Span { Text = "Hubly", TextColor = Cyan } } } };
        return Row(logo, name);
    }
    private void Auth(bool signup = false, bool recovery = false)
    {
        signedIn = false;
        var email = Field("E-mail", "", Keyboard.Email);
        var password = Field("Senha", "", secret: true);
        var name = Field("Seu nome");
        var form = Stack(Brand(), Text(recovery ? "Recuperar acesso" : signup ? "Crie sua conta" : "Bem-vindo de volta", 27, bold: true),
            Text(recovery ? "Enviaremos um link de recuperação para seu e-mail." : "Sua vida de entretenimento em um só lugar.", 14, Muted));
        form.Spacing = 15;
        if (signup) form.Children.Add(name);
        form.Children.Add(email);
        if (!recovery) form.Children.Add(password);
        var submit = Button(recovery ? "Enviar link" : signup ? "Criar conta" : "Entrar", async () =>
        {
            if (string.IsNullOrWhiteSpace(email.Text) || (!recovery && string.IsNullOrWhiteSpace(password.Text))) throw new Exception("Preencha os dados da conta.");
            if (recovery) { await api.Recover(email.Text.Trim()); await DisplayAlertAsync("Recuperação", "Confira seu e-mail e siga o link.", "OK"); Auth(); return; }
            if (signup && !await api.Register(email.Text.Trim(), password.Text, name.Text ?? "")) { await DisplayAlertAsync("Conta criada", "Confirme seu e-mail e entre.", "OK"); Auth(); return; }
            if (!signup) await api.Login(email.Text.Trim(), password.Text);
            signedIn = true;
            await Navigate(0);
        }, true);
        form.Add(submit);
        password.Completed += (_, _) => ((IButtonController)submit).SendClicked();
        if (!recovery) form.Children.Add(Button(signup ? "Já tenho uma conta" : "Criar conta", () => { Auth(!signup); return Task.CompletedTask; }));
        form.Children.Add(Button(recovery ? "Voltar" : "Esqueci minha senha", () => { Auth(false, !recovery); return Task.CompletedTask; }));
        var hero = Panel(new Image { Source = "mediahubly_hero.png", Aspect = Aspect.AspectFit }, 0);
        hero.BackgroundColor = Color.FromArgb("#FFF4D9");
        hero.StrokeThickness = 0;
        var card = Panel(form, new Thickness(24));
        var check = Button("Verificar atualização", async () =>
        {
            await CheckUpdate(true);
            if (update != null) await ShowUpdate();
        });
        check.BackgroundColor = Colors.Transparent;
        check.TextColor = Cyan;
        var footer = Pair(Text("v" + Updates.Installed, 12, Muted), check);
        var right = Stack(card, footer);
        var layout = new Grid { RowSpacing = 14, ColumnSpacing = 38, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
        layout.Add(hero);
        layout.Add(right);
        void Resize()
        {
            if (Width <= 0) return;
            bool split = Width >= 880;
            double available = Math.Min(1040, Width - 36);
            layout.WidthRequest = available;
            layout.ColumnDefinitions = split ? new() { new(GridLength.Star), new(405) } : new() { new(GridLength.Star) };
            layout.RowDefinitions = split ? new() { new(GridLength.Auto) } : new() { new(GridLength.Auto), new(GridLength.Auto) };
            Grid.SetColumn(right, split ? 1 : 0);
            Grid.SetRow(right, split ? 0 : 1);
            right.WidthRequest = split ? 405 : Math.Min(available, 460);
            right.HorizontalOptions = LayoutOptions.Center;
            hero.VerticalOptions = LayoutOptions.Center;
            hero.HorizontalOptions = LayoutOptions.Center;
            hero.WidthRequest = split ? available - 443 : Math.Min(available, 460);
            hero.HeightRequest = split ? (available - 443) * .75 : Math.Clamp(Height * .22, 125, 220);
        }
        Resize();
        var screen = new ScrollView { Content = layout, Padding = new Thickness(0, 18) };
        screen.SizeChanged += (_, _) => Resize();
        Content = screen;
    }
    private void ArrangeShell()
    {
        wide = Width >= 800;
        shell.Children.Clear();
        shell.RowDefinitions.Clear();
        shell.ColumnDefinitions.Clear();
        if (wide)
        {
            shell.ColumnDefinitions.Add(new ColumnDefinition { Width = 215 });
            shell.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
            var sidebar = Stack(Brand(), Text("BIBLIOTECA PESSOAL", 10, Muted, true));
            sidebar.Padding = 18;
            for (int i = 0; i < nav.Length; i++)
            {
                int index = i;
                var button = Button(nav[i], () => Navigate(index), selected == i);
                button.ImageSource = Glyph(icons[i], selected == i);
                sidebar.Children.Add(button);
            }
            sidebar.Children.Add(Text("v" + Updates.Installed, 11, Muted));
            sidebar.BackgroundColor = Surface;
            shell.Add(sidebar, 0, 0);
            shell.Add(scroll, 1, 0);
        }
        else
        {
            shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Star });
            shell.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            shell.Add(scroll, 0, 0);
            var bottom = new Grid { BackgroundColor = Surface, ColumnSpacing = 2, Padding = new Thickness(4, 6) };
            for (int i = 0; i < nav.Length; i++)
            {
                int index = i;
                bottom.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
                var b = Button(nav[i], () => Navigate(index), selected == i);
                b.ImageSource = Glyph(icons[i], selected == i);
                b.ContentLayout = new Microsoft.Maui.Controls.Button.ButtonContentLayout(Microsoft.Maui.Controls.Button.ButtonContentLayout.ImagePosition.Top, 4);
                b.Padding = 1; b.FontSize = 10; b.HeightRequest = 56;
                bottom.Add(b, i, 0);
            }
            shell.Add(bottom, 0, 1);
        }
        if (Content != shell) Content = shell;
    }
    private void Header(string title, string subtitle)
    {
        var top = Stack();
        if (!wide) top.Children.Add(Brand());
        top.Children.Add(Text(title, 29, bold: true));
        top.Children.Add(Text(subtitle, 14, Muted));
        body.Children.Add(top);
        if (updateArea.Parent is Layout previous) previous.Children.Remove(updateArea);
        body.Children.Add(updateArea);
        RenderUpdateBanner();
    }
    private async Task Navigate(int index)
    {
        selected = index;
        int request = ++revision;
        ArrangeShell();
        body.Children.Clear();
        await scroll.ScrollToAsync(0, 0, false);
        try
        {
            switch (index)
            {
                case 0: await Library(request); break;
                case 1: Discover(); break;
                case 2: await Feed(request); break;
                case 3: await Lists(request); break;
                case 4: await Profile(request); break;
                case 5: Settings(); break;
            }
        }
        catch (Exception e)
        {
            if (request != revision) return;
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
            else if (!signedIn && update != null && !manual) await ShowUpdate();
        }
        catch (Exception e) { if (manual) await DisplayAlertAsync("Atualizações", e.Message, "OK"); }
    }
    private void RenderUpdateBanner()
    {
        updateArea.Children.Clear();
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
        Header("Configurações", "Gerencie sua experiência no MediaHubly.");
        body.Children.Add(Panel(Stack(Text("Atualização do aplicativo", 20, bold: true), Text("Versão instalada · " + Updates.Installed, 14, Muted),
            Button("Verificar atualizações", async () => { await CheckUpdate(true); if (update != null) await ShowUpdate(); }, true))));
        var key = Field("Chave TMDB opcional", Preferences.Default.Get("tmdb.key", ""), secret: true);
        body.Children.Add(Panel(Stack(Text("Integrações", 20, bold: true), Text("Use sua chave TMDB para a busca de filmes.", 14, Muted), key, Button("Salvar", () => { Preferences.Default.Set("tmdb.key", key.Text ?? ""); return Task.CompletedTask; }))));
        body.Children.Add(Panel(Stack(Text("Conta", 20, bold: true), Text(api.Email, 14, Muted), Button("Sair da conta", async () => { await api.Logout(); revision++; Auth(); }))));
    }
}
