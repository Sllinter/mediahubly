using static MediaHubly.Backend;

namespace MediaHubly;

internal partial class HubPage
{
    private static Color CategoryColor(MediaKind media) => Color.FromArgb(media.Type switch
    {
        "game" => "#3b82f6",
        "movie" => "#ec4899",
        "series" => "#8b5cf6",
        _ => "#10b981"
    });
    private View Counter(string title, int total, string glyph, string from, string to)
    {
        var badge = Panel(Icon(glyph, White, wide ? 23 : 17), 0);
        badge.WidthRequest = badge.HeightRequest = wide ? 48 : 32;
        badge.Background = Gradient(from, to);
        badge.StrokeThickness = 0;
        badge.HorizontalOptions = LayoutOptions.End;
        var caption = Text(title.ToUpperInvariant(), wide ? 11 : 9, Muted, true);
        caption.CharacterSpacing = 1;
        var number = Heading(total.ToString(), wide ? 36 : 22);
        var info = Stack(caption, number);
        info.Spacing = 3;
        return Panel(PageWidth > 640 ? Pair(info, badge) : Stack(badge, info), wide ? 20 : 12);
    }
    private View Mini(Work work, bool readOnly = false)
    {
        var entry = new Grid { ColumnDefinitions = { new(46), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 12 };
        entry.Add(Picture(work.Cover, 62, 46));
        var details = Stack(OneLine(work.Title, 14, White, true), OneLine(work.Status + "  ·  " + work.Media.Label, 11, Muted));
        details.VerticalOptions = LayoutOptions.Center;
        details.Spacing = 4;
        entry.Add(details, 1);
        if (work.Rating > 0) entry.Add(Text("★ " + work.Rating, 12, Yellow, true), 2);
        return Tap(entry, () => { Details(work, readOnly); return Task.CompletedTask; });
    }
    private View Genres(List<Work> works)
    {
        var area = Stack(Heading("Distribuição por Gênero", 21), Text("Análise visual da sua biblioteca de mídia", 13, Muted));
        area.Add(Columns(PageWidth >= 700 ? 2 : 1, Categories.Select(media =>
        {
            var color = CategoryColor(media);
            var chart = Stack(Row(Icon(media.Icon, color), Heading(media.Label.ToUpperInvariant(), 14, color)));
            var groups = works.Where(item => item.Media == media).SelectMany(item => Value(item.Item, "genres").Split([',', '|', ';'], StringSplitOptions.RemoveEmptyEntries))
                .Select(genre => genre.Trim(' ', '"', '[', ']')).Where(genre => genre.Length > 0).GroupBy(genre => genre, StringComparer.CurrentCultureIgnoreCase).OrderByDescending(group => group.Count()).ToList();
            int total = groups.Sum(g => g.Count());
            foreach (var group in groups.Take(5))
            {
                chart.Add(Pair(OneLine(group.Key, 12), Text(group.Count().ToString(), 12, Muted)));
                chart.Add(new ProgressBar { ProgressColor = color, Progress = (double)group.Count() / total, HeightRequest = 6 });
            }
            if (total == 0) chart.Add(Text("Sem gêneros registrados", 13, Muted));
            return Panel(chart);
        })));
        return area;
    }
    private async Task Dashboard(int request)
    {
        var greeting = Stack(Heading("OLÁ, " + (Optional(DisplayName)?.Split(' ')[0] ?? "Viajante").ToUpperInvariant() + "!", wide ? 54 : 26),
            Text("Bem-vindo de volta ao seu universo de mídia.", wide ? 18 : 13, Muted));
        body.Add(greeting);
        var busy = new ActivityIndicator { IsRunning = true, Color = Cyan };
        body.Add(busy);
        var items = await Collection();
        if (request != revision) return;
        body.Remove(busy);
        var done = items.Where(i => MediaKind.Done(i.Item)).ToList();
        body.Add(Columns(wide ? 4 : 2, [
            Counter("Total de Itens",items.Count,"\ue100","#3b82f6","#2563eb"),
            Counter("Em Progresso",items.Count(i=>MediaKind.Active(i.Item)),"\ue080","#f97316","#ea580c"),
            Counter("Completados",done.Count,"\ue226","#22c55e","#16a34a"),
            Counter("Add Hoje",items.Count(i=>i.Added.Date==DateTime.Today),"\ue13d","#06b6d4","#0891b2"),
            Counter("Platinas",items.Count(i=>i.Platinum),"\ue373","#eab308","#ca8a04")
        ], wide ? 20 : 9));
        var main = Stack();
        var side = Stack();
        main.Spacing = side.Spacing = 22;
        var year = DateTime.Today.Year;
        var completed = done.Where(i => DateTime.TryParse(Value(i.Item, "finish_date", Value(i.Item, "status_marked_at", Value(i.Item, "added_at"))), out var date) && date.Year == year).ToList();
        var recap = Stack(Heading("RETROSPECTIVA " + year, wide ? 23 : 18), Text("Suas conquistas e finalizações deste ano", 12, Muted));
        main.Add(Pair(recap, Link("VER TUDO", () =>
        {
            var list = Stack(Heading("Retrospectiva " + year, 25), Text($"{completed.Count} obras concluídas", 14, Muted));
            foreach (var work in completed) list.Add(Mini(work));
            Modal(list);
            return Task.CompletedTask;
        })));
        if (completed.Count == 0)
            main.Add(Panel(Stack(Icon("\ue373", Muted, 32), Center(Text("Você ainda não completou nenhum item este ano. Registre seus jogos zerados, filmes assistidos ou livros lidos para vê-los aqui.", 14, Muted)), Center(Button("Ir para Biblioteca", () => Go(0), true))), 26));
        else main.Add(Strip(completed.Take(12).Select(work => Tap(Picture(work.Cover, 168, 112), () => { Details(work); return Task.CompletedTask; })).ToArray()));
        var active = items.Where(i => MediaKind.Active(i.Item)).Take(6).ToList();
        if (active.Count > 0)
        {
            var ongoing = Stack(Heading("Em Progresso", 20));
            foreach (var item in active) ongoing.Add(Mini(item));
            main.Add(Panel(ongoing));
        }
        main.Add(Genres(items));
        main.Add(Columns(PageWidth > 690 ? 2 : 1, Categories.Select(m =>
        {
            var title = m.Label + (m.Type == "series" ? " Favoritas" : " Favoritos");
            var block = Stack(Row(Icon(m.Icon, CategoryColor(m)), Heading(title, 17)));
            foreach (var work in items.Where(w => w.Media == m && w.Rating > 0).OrderByDescending(w => w.Rating).Take(3)) block.Add(Mini(work));
            if (block.Count == 1) block.Add(Text("Sem avaliações", 13, Muted));
            return Panel(block);
        })));
        var recent = Stack(Pair(Heading("Adicionados recentemente", 18), IconAction("\ue06f", "Ver biblioteca", () => Go(0))));
        if (items.Count == 0) recent.Add(Button("Adicionar", () => Go(1), true));
        foreach (var item in items.Take(5)) recent.Add(Mini(item));
        side.Add(Panel(recent));
        string[] topics = ["Sugestão de Recurso", "Reportar Bug", "Outro"];
        var topic = Pick("Tópico", topics, topics[0]);
        var message = Multiline("Escreva sua sugestão aqui...");
        message.MaxLength = 500;
        side.Add(Panel(Stack(Heading("Sugestões & Feedback", 19), Text("Tópico"), topic, Text("Mensagem"), message, Button("Enviar", async () =>
        {
            if (Optional(message.Text) == null) return;
            string[] codes = ["feature", "bug", "other"];
            await api.Insert("suggestions", new { user_id = api.UserId, suggestion_topic = codes[topic.SelectedIndex], suggestion_text = message.Text.Trim(), created_at = DateTimeOffset.UtcNow });
            message.Text = "";
            await DisplayAlertAsync("Enviado!", "Obrigado pelo feedback.", "OK");
        }, true))));
        if (wide)
        {
            var grid = new Grid { ColumnDefinitions = { new(new GridLength(2, GridUnitType.Star)), new(GridLength.Star) }, ColumnSpacing = 24 };
            grid.Add(main); grid.Add(side, 1);
            body.Add(grid);
        }
        else { body.Add(main); body.Add(side); }
    }
}
