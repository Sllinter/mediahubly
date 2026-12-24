using Microsoft.Maui.Controls.Shapes;

namespace MediaHubly;

internal partial class HubPage
{
    private static Button BlueButton(string label, Func<Task> action)
    {
        var button = Button(label, action);
        button.BackgroundColor = Blue;
        button.TextColor = White;
        button.HeightRequest = 48;
        button.Padding = new Thickness(18, 8);
        return button;
    }
    private static Border Sticker(string title, string caption, Color color, double angle, bool small)
    {
        var foreground = color == Blue ? White : Ink;
        var lines = Stack(Heading(title, small ? 8 : 10, foreground), Text(caption, small ? 9 : 11, foreground, true));
        lines.Spacing = 3;
        var card = Panel(lines, new Thickness(small ? 8 : 14, small ? 6 : 11));
        card.Rotation = angle;
        card.BackgroundColor = color;
        card.Stroke = Bg;
        card.StrokeThickness = 2;
        card.MinimumWidthRequest = small ? 92 : 140;
        card.Shadow = new Shadow { Brush = Colors.Black, Offset = new Point(3, 4), Radius = 1, Opacity = .7f };
        return card;
    }
    private View Illustration()
    {
        var canvas = new Grid();
        var picture = Panel(new Image { Source = "mediahubly_hero.png", Aspect = Aspect.AspectFill }, 0);
        var shape = new RoundRectangle { CornerRadius = compact ? new CornerRadius(94, 74, 87, 65) : new CornerRadius(156, 115, 140, 108) };
        picture.StrokeShape = shape;
        picture.StrokeThickness = 2;
        picture.Rotation = 1;
        picture.Shadow = new Shadow { Brush = Yellow, Offset = new Point(10, 12), Radius = 1, Opacity = 1 };
        picture.Margin = new Thickness(10, 20, 16, 22);
        picture.BackgroundColor = Color.FromArgb("#fff4d9");
        canvas.Add(picture);
        var watching = Sticker("ASSISTINDO", "ep. 07 de 10", Blue, -4, compact);
        var gaming = Sticker("JOGANDO", "42 horas e contando", Coral, 3, compact);
        var reading = Sticker("LENDO", "página 186", Yellow, -2, compact);
        watching.HorizontalOptions = LayoutOptions.Start;
        watching.VerticalOptions = gaming.VerticalOptions = LayoutOptions.Start;
        gaming.HorizontalOptions = reading.HorizontalOptions = LayoutOptions.End;
        reading.VerticalOptions = LayoutOptions.End;
        reading.Margin = new Thickness(0, 0, 22, 12);
        canvas.Add(watching); canvas.Add(gaming); canvas.Add(reading);
        void Fit(double width)
        {
            canvas.HeightRequest = width * .75 + 22;
            watching.Margin = new Thickness(0, width * .19, 0, 0);
            gaming.Margin = new Thickness(0, width * .10, 0, 0);
        }
        Fit(compact ? Math.Min(PageWidth - 40, 530) : Math.Min(PageWidth * .49, 610));
        canvas.SizeChanged += (_, _) => { if (canvas.Width > 0) Fit(canvas.Width); };
        canvas.MaximumWidthRequest = 630;
        canvas.VerticalOptions = LayoutOptions.Center;
        return canvas;
    }
    private void Landing()
    {
        signedIn = false;
        showingLanding = true;
        compact = PageWidth < 900;
        Background = Color.FromArgb("#070a10");
        var page = new ScrollView();
        var content = Stack();
        content.Padding = new Thickness(compact ? 18 : 42, 0, compact ? 18 : 42, 50);
        content.MaximumWidthRequest = 1320;
        content.Spacing = compact ? 28 : 55;
        var why = Stack(Heading("Uma biblioteca para quatro tipos de mídia.", compact ? 26 : 38), Text("Adicione cada título ao seu perfil. Depois, filtre a biblioteca por categoria, status ou nota.", 16, Muted));
        var features = Stack(Heading("O que você pode fazer no MediaHubly.", compact ? 26 : 38));
        var steps = Stack(Heading("Crie sua conta e adicione a primeira obra.", compact ? 26 : 38));
        Task Login() { Auth(); return Task.CompletedTask; }
        Task Register() { Auth(true); return Task.CompletedTask; }
        var top = new Grid { HeightRequest = compact ? 72 : 86, ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
        top.Add(Brand(compact));
        if (!compact)
            top.Add(Center(Row(Link("Por que usar?", () => page.ScrollToAsync(why, ScrollToPosition.Start, true)), Link("Por dentro", () => page.ScrollToAsync(features, ScrollToPosition.Start, true)), Link("Como funciona", () => page.ScrollToAsync(steps, ScrollToPosition.Start, true)), Link("Explorar", Login))), 1);
        var actions = Row(Link("Entrar", Login, White));
        if (PageWidth > 440) actions.Add(BlueButton("Criar minha conta", Register));
        actions.VerticalOptions = LayoutOptions.Center;
        top.Add(actions, 2);
        content.Add(Stack(top, new BoxView { HeightRequest = 1, Color = Line }, GuestUpdateButton()));
        var eyebrow = Panel(Heading("✦   FILMES, SÉRIES, JOGOS E LIVROS", 10, Ink), new Thickness(13, 8));
        eyebrow.BackgroundColor = Yellow;
        eyebrow.Rotation = -1;
        eyebrow.HorizontalOptions = LayoutOptions.Start;
        double size = compact ? Math.Clamp(PageWidth * .108, 32, 51) : Math.Clamp(PageWidth * .05, 49, 69);
        var headline = Heading("", size);
        headline.FormattedText = new FormattedString
        {
            Spans ={
            new Span {Text="Organize tudo o que você ",FontFamily="Black",FontSize=size,TextColor=White},
            new Span {Text="assiste, joga e lê.",FontFamily="Black",FontSize=size,TextColor=Blue}
        }
        };
        headline.CharacterSpacing = -size * .05;
        var description = Text("Monte sua biblioteca, registre o progresso e marque o que você já terminou ou ainda quer começar.", compact ? 16 : 18, Color.FromArgb("#aab5c6"));
        description.LineHeight = 1.46;
        var start = BlueButton("Criar conta grátis   →", Register);
        var explore = Link("Explorar o catálogo  ↗", Login, White);
        var copy = Stack(eyebrow, headline, description, PageWidth < 420 ? Stack(start, explore) : Row(start, explore), Text("✓   Cadastro gratuito. Não precisa de cartão.", 11, Muted));
        copy.Spacing = compact ? 16 : 24;
        copy.VerticalOptions = LayoutOptions.Center;
        var hero = Columns(compact ? 1 : 2, [copy, Illustration()], compact ? 16 : 56);
        hero.MinimumHeightRequest = compact ? 0 : 500;
        content.Add(hero);
        var ticker = Panel(Center(Heading("Filmes para assistir    •    Séries em andamento    •    Jogos zerados    •    Livros na fila", compact ? 14 : 20)), 18);
        ticker.BackgroundColor = Blue;
        ticker.Rotation = -1;
        content.Add(ticker);
        why.Add(Columns(compact ? 2 : 4, Categories.Select(m => Panel(Stack(Icon(m.Icon, Blue, 32), Center(Heading(m.Label, 18)))))));
        content.Add(why);
        View Feature(string glyph, string title, string detail, Color color) => Panel(Stack(Icon(glyph, color, 28), Heading(title, 19), Text(detail, 14, Muted)), 22);
        features.Add(Columns(compact ? 1 : 3, [
            Feature("\ue151","Adicione pelo catálogo","Pesquise pelo título. Encontre a capa e o ano da obra.",Blue),
            Feature("\ue106","Atualize o status","Marque como jogando, zerado, pausado, abandonado ou wishlist.",Coral),
            Feature("\ue0f2","Registre sua opinião","Dê uma nota e escreva comentários ou resenhas para consultar depois.",Yellow)]));
        content.Add(features);
        steps.Add(Columns(compact ? 1 : 3, [
            Feature("\ue19f","Crie sua conta","Informe seu nome, email e senha.",Blue),
            Feature("\ue151","Busque um título","Pesquise um filme, série, jogo ou livro pelo nome.",Yellow),
            Feature("\ue0f2","Salve na biblioteca","Escolha o status e, se quiser, adicione uma nota ou comentário.",Coral)]));
        steps.Add(Center(BlueButton("Criar conta grátis   →", Register)));
        content.Add(steps);
        content.Add(Center(UpdateLink()));
        page.Content = content;
        Content = page;
    }
    private Button GuestUpdateButton()
    {
        // WinUI cannot show a dialog while the first page is still attaching to its XamlRoot.
        guestUpdate = Center(Button("", ShowUpdate, true));
        RenderUpdateBanner();
        return guestUpdate;
    }
    private Button UpdateLink() => Link("MediaHubly " + Updates.Installed + "  ·  Verificar atualização", async () => { await CheckUpdate(true); if (update != null) await ShowUpdate(); }, Muted, 12);
    private void Auth(bool signup = false, bool recovery = false, string address = "")
    {
        showingLanding = false;
        Background = Gradient("#091425", "#07090e", "#080b13", "#091225");
        var email = Field("seu@email.com", address, Keyboard.Email);
        var name = Field("Seu nome");
        var password = Field("••••••••", secret: true);
        var confirm = Field("••••••••", secret: true);
        var title = Center(Heading(recovery ? "Recuperar acesso" : signup ? "Criar Conta" : "Bem-vindo de volta", 29));
        var intro = Center(Text(recovery ? "Enviaremos um link para seu email." : signup ? "Comece sua jornada de organização hoje" : "Entre para continuar sua jornada", 14, Muted));
        var form = Stack();
        form.Spacing = 20;
        Label Caption(string label) => Text(label, 12, Muted, true);
        if (signup) form.Add(Stack(Caption("NOME"), SearchBox(name, "\ue19f", radius: 8)));
        form.Add(Stack(Caption("EMAIL"), SearchBox(email, "\ue10f", radius: 8)));
        if (!recovery)
        {
            var eye = IconAction("\ue0ba", "Mostrar senha", () => { password.IsPassword = !password.IsPassword; return Task.CompletedTask; });
            var forgot = Link("Esqueceu a senha?", () => { Auth(false, true, email.Text); return Task.CompletedTask; }, Cyan, 12);
            form.Add(Stack(signup ? Caption("SENHA") : Pair(Caption("SENHA"), forgot), SearchBox(password, "\ue10b", eye, 8)));
            if (signup) form.Add(Stack(Caption("CONFIRMAR"), SearchBox(confirm, "\ue10b", radius: 8)));
        }
        var submit = BlueButton(recovery ? "ENVIAR LINK" : signup ? "CRIAR CONTA" : "ENTRAR    →", async () =>
        {
            if (Optional(email.Text) == null || (!recovery && Optional(password.Text) == null)) throw new Exception("Preencha os dados da conta.");
            if (recovery)
            {
                await api.Recover(email.Text.Trim());
                await DisplayAlertAsync("Recuperação", "Confira seu email e siga o link.", "OK");
                Auth(address: email.Text);
                return;
            }
            if (signup)
            {
                if (Optional(name.Text) == null) throw new Exception("Informe seu nome.");
                if (password.Text != confirm.Text) throw new Exception("As senhas devem ser iguais.");
                if (!await api.Register(email.Text.Trim(), password.Text, name.Text.Trim()))
                {
                    await DisplayAlertAsync("Confirme seu Email", "Confirme seu email e entre.", "OK");
                    Auth(address: email.Text);
                    return;
                }
            }
            else await api.Login(email.Text.Trim(), password.Text);
            signedIn = true;
            guestUpdate = null;
            Background = Bg;
            await Navigate(6);
        });
        submit.Background = Gradient("#00A3FF", "#0066FF");
        form.Add(submit);
        (recovery ? email : signup ? confirm : password).Completed += (_, _) => ((IButtonController)submit).SendClicked();
        form.Padding = PageWidth < 430 ? 20 : 32;
        var stripe = new BoxView { HeightRequest = 4, Background = Gradient("#00A3FF", "#00E0FF", "#0066FF") };
        var card = Panel(Stack(stripe, form), 0);
        var back = Link(signup || recovery ? "Entrar" : "Cadastre-se", () => { Auth(!signup && !recovery, false, email.Text); return Task.CompletedTask; }, Cyan);
        var content = Stack(Center(Tap(Brand(), () => { Landing(); return Task.CompletedTask; })), title, intro, GuestUpdateButton(), card,
            Center(Row(Text(signup || recovery ? "Já tem uma conta?" : "Não tem uma conta?", 14, Muted), back)), Center(UpdateLink()));
        content.Spacing = 16;
        content.Padding = new Thickness(18, 34);
        content.VerticalOptions = LayoutOptions.Center;
        content.WidthRequest = Math.Min(438, PageWidth);
        var screen = new ScrollView { Content = Center(content) };
        screen.SizeChanged += (_, _) => content.WidthRequest = Math.Min(438, PageWidth);
        Content = screen;
    }
}
