using System.Text.Json.Nodes;
using static MediaHubly.Backend;

namespace MediaHubly;

internal partial class HubPage
{
    private int profileTab;
    private async Task Feed(int request)
    {
        body.Add(Pair(Stack(Heading("Feed", 30), Text("Atividades dos seus amigos", 14, Muted)), IconAction("\ue087", "Atualizar feed", () => Navigate(2))));
        body.Add(Strip(Tab("Atividades", "\ue14a", true, () => Navigate(2)), Tab("Publicações", "\ue40d", false, () => Navigate(8))));
        var feed = Stack();
        body.Add(feed);
        int offset = 0;
        async Task More()
        {
            var activities = await api.Activities(offset);
            if (request != revision) return;
            if (activities.Count == 0 && offset == 0)
            {
                feed.Add(Panel(Stack(Icon("\ue1a4", Cyan, 38), Center(Heading("Seu feed está vazio", 19)), Center(Text("Encontre usuários para ver o que eles estão adicionando à biblioteca!", 14, Muted)), Center(Button("Explorar Usuários", Users, true))), 30));
                return;
            }
            foreach (var activity in activities)
            {
                var media = Categories.FirstOrDefault(m => m.Type == Value(activity, "media_type")) ?? MediaKind.All[0];
                var author = new JsonObject { ["name"] = Value(activity, "user_name"), ["avatar_url"] = Value(activity, "user_avatar") };
                var work = new Work(media, activity);
                var when = work.Added == DateTime.MinValue ? "" : work.Added.ToString("dd/MM/yyyy · HH:mm");
                var content = Stack(Person(author, when), Row(Icon(media.Icon, CategoryColor(media), 16), Text(media.Label, 12, Muted), StatusTag(work.Status)), Heading(work.Title, 20));
                if (work.Rating > 0) content.Add(Text("★  " + work.Rating + "/10", 14, Yellow, true));
                content.Add(Link("Adicionar à biblioteca", () =>
                {
                    AddResult(media, new(Value(activity, "external_id"), work.Title, Value(activity, "image_url"), Value(activity, "year")));
                    return Task.CompletedTask;
                }, Cyan));
                var cover = Picture(Value(activity, "image_url"), wide ? 204 : 180, wide ? 144 : null);
                content.Padding = 16;
                var row = new Grid { ColumnDefinitions = { new(144), new(GridLength.Star) } };
                if (wide) { row.Add(cover); row.Add(content, 1); }
                feed.Add(Panel(wide ? row : Stack(cover, content), 0));
            }
            offset += activities.Count;
            if (activities.Count == 15)
            {
                Button? more = null;
                more = Button("Carregar mais", async () => { await More(); feed.Remove(more!); });
                feed.Add(more);
            }
            else feed.Add(Center(Text("Fim do feed", 12, Muted)));
        }
        await More();
    }
    private async Task Profile(int request)
    {
        body.Add(Banner(account, false));
        var stats = new ContentView();
        body.Add(stats);
        string[] labels = ["Biblioteca", "Favoritos", "Análise", "Listas", "Platinas", "Conexões"];
        string[] glyphs = ["\ue100", "\ue176", "\ue068", "\ue106", "\ue373", "\ue1a4"];
        body.Add(Strip(labels.Select((name, i) => Tab(name, glyphs[i], profileTab == i, () => { profileTab = i; return Navigate(4); })).ToArray()));
        var counts = await Task.WhenAll(new[] { "follower_id", "following_id" }.Select(field => api.All("user_follows", "select=" + field + "&" + field + "=eq." + api.UserId + "&order=id")));
        if (request != revision) return;
        stats.Content = Columns(2, [Center(Text($"{counts[1].Count}  Seguidores", 14, White, true)), Center(Text($"{counts[0].Count}  Seguindo", 14, White, true))]);
        if (profileTab == 3) { await Lists(request); return; }
        if (profileTab == 5)
        {
            Header("Conexões", "Redes sociais e plataformas de jogos");
            var links = await api.Select("user_social_links", "select=platform,url&" + api.Own);
            if (request != revision) return;
            foreach (var link in links)
            {
                if (Uri.TryCreate(Value(link, "url"), UriKind.Absolute, out var url) && url.Scheme == "https")
                    body.Add(Panel(Pair(Text(Value(link, "platform"), 16, White, true), Link("Abrir ↗", async () => await Launcher.Default.OpenAsync(url), Cyan))));
            }
            if (links.Count == 0) body.Add(Text("Nenhuma conexão adicionada.", 14, Muted));
            return;
        }
        var items = await Collection();
        if (request != revision) return;
        if (profileTab == 2) { body.Add(Genres(items)); return; }
        if (profileTab == 1) { Header("Favoritos", "As melhores avaliações da coleção (Nota 9+)"); items = items.Where(i => i.Rating >= 9).OrderByDescending(i => i.Rating).ToList(); }
        if (profileTab == 4) { Header("Platinas & 100%", "Jogos completados ao máximo"); items = items.Where(i => i.Platinum).ToList(); }
        var gallery = Stack();
        var source = items;
        MediaKind? category = null;
        var tabs = new ContentView();
        var sort = Pick("Ordenar por", ["Atualizado recentemente", "Atualizado há mais tempo", "Adicionado recentemente", "Adicionado há mais tempo", "Título (A-Z)", "Título (Z-A)", "Maior avaliação", "Menor avaliação"], "Atualizado recentemente");
        if (profileTab == 0)
        {
            body.Add(tabs);
            body.Add(Pair(Text("Ordenar por", 12, Muted), sort));
        }
        body.Add(gallery);
        int shown = 0;
        void Filter()
        {
            gallery.Clear();
            shown = 0;
            var filtered = source.Where(work => category == null || category == work.Media);
            DateTime Updated(Work work) => DateTimeOffset.TryParse(Value(work.Item, "updated_at"), out var time) ? time.LocalDateTime : work.Added;
            items = (sort.SelectedIndex switch
            {
                0 when profileTab == 0 => filtered.OrderByDescending(Updated),
                1 => filtered.OrderBy(Updated),
                2 => filtered.OrderByDescending(work => work.Added),
                3 => filtered.OrderBy(work => work.Added),
                4 => filtered.OrderBy(work => work.Title),
                5 => filtered.OrderByDescending(work => work.Title),
                6 => filtered.OrderByDescending(work => work.Rating),
                7 => filtered.OrderBy(work => work.Rating),
                _ => filtered
            }).ToList();
            if (profileTab == 0) tabs.Content = Strip(Categories.Cast<MediaKind?>().Prepend(null).Select(media =>
                Tab(media?.Label ?? "Todos", media?.Icon ?? "\ue529", category == media, () => { category = media; Filter(); return Task.CompletedTask; })).ToArray());
            if (items.Count == 0) gallery.Add(Center(Text("Nenhum item encontrado", 16, Muted)));
            else Show();
        }
        void Show()
        {
            var batch = items.Skip(shown).Take(24).ToList();
            gallery.Add(Cards(batch.Select(i => Poster(i))));
            shown += batch.Count;
            if (shown < items.Count)
            {
                Button? more = null;
                more = Button("Mostrar mais", () => { gallery.Remove(more!); Show(); return Task.CompletedTask; });
                gallery.Add(more);
            }
        }
        sort.SelectedIndexChanged += (_, _) => Filter();
        Filter();
    }
    private void ListSettings(JsonObject? list)
    {
        var name = Field("Ex: Meus jogos favoritos", Value(list, "name"));
        var description = Multiline("Sobre o que é esta lista?", Value(list, "description"));
        var form = Stack(Heading(list == null ? "Criar Lista" : "Editar Lista", 24), Text("Nome da Lista"), name, Text("Descrição"), description);
        form.Add(Button("Salvar", async () =>
        {
            if (Optional(name.Text) is not string title) throw new Exception("Informe o nome da lista.");
            var payload = new { user_id = api.UserId, name = title, description = Optional(description.Text) };
            if (list == null) await api.Insert("custom_lists", payload);
            else await api.Update("custom_lists", "id=eq." + RowId(list) + "&" + api.Own, payload);
            await Navigation.PopModalAsync();
            await Navigate(4);
        }, true));
        if (list != null) form.Add(Link("Excluir Lista", async () =>
        {
            if (!await Navigation.ModalStack.Last().DisplayAlertAsync("Excluir Lista?", Value(list, "name"), "Excluir", "Cancelar")) return;
            await api.Delete("custom_lists", "id=eq." + RowId(list) + "&" + api.Own);
            await Navigation.PopModalAsync();
            await Navigate(4);
        }, Coral));
        Modal(form);
    }
    private async Task Lists(int request)
    {
        body.Add(Pair(Stack(Heading("Listas Pessoais", 21), Text("Coleções curadas pelo usuário", 13, Muted)), Button("+ Criar Lista", () => { ListSettings(null); return Task.CompletedTask; }, true)));
        var lists = await api.All("custom_lists", "select=*&" + api.Own + "&order=created_at.desc,id.asc");
        if (request != revision) return;
        if (lists.Count == 0) { body.Add(Center(Text("Nenhuma lista encontrada", 16, Muted))); return; }
        var collection = await Collection();
        if (request != revision) return;
        var index = collection.ToDictionary(w => RowId(w.Item));
        foreach (var list in lists)
        {
            var section = Stack();
            string id = RowId(list);
            var card = Stack(Pair(Heading(Value(list, "name"), 20), IconAction("\ue154", "Configurações", () => { ListSettings(list); return Task.CompletedTask; })), Text(Value(list, "description", "Lista Personalizada"), 14, Muted));
            card.Add(Button("Obras na lista", async () => { if (section.Count == 0) await Open(); else section.Clear(); }));
            card.Add(section);
            body.Add(Panel(card));
            async Task Open()
            {
                var rows = await api.All("custom_list_items", "select=*&list_id=eq." + id + "&order=added_at.asc,id.asc");
                var existing = rows.Select(r => Value(r, "media_entry_id")).ToHashSet();
                section.Clear();
                var query = Field("Buscar na lista...");
                var results = Stack();
                void Filter()
                {
                    results.Clear();
                    foreach (var row in rows)
                    {
                        index.TryGetValue(Value(row, "media_entry_id"), out var work);
                        if (work != null && !work.Title.Contains(query.Text ?? "", StringComparison.CurrentCultureIgnoreCase)) continue;
                        var remove = IconAction("\ue18e", "Remover da lista", async () =>
                        {
                            await api.Delete("custom_list_items", "id=eq." + RowId(row) + "&list_id=eq." + id);
                            await Open();
                        }, Coral);
                        results.Add(Pair(work == null ? Text("Título indisponível") : Mini(work), remove));
                    }
                    if (results.Count == 0) results.Add(Text("Nenhuma obra encontrada.", 14, Muted));
                }
                query.TextChanged += (_, _) => Filter();
                section.Add(SearchBox(query));
                section.Add(Button("+ Adicionar Obras", () =>
                {
                    var input = Field("Buscar na sua biblioteca...");
                    var choices = Stack();
                    var chosen = new HashSet<Work>();
                    var submit = Button("Adicionar", async () =>
                    {
                        if (chosen.Count == 0) return;
                        await api.Insert("custom_list_items", chosen.Select(work => new { list_id = id, media_entry_id = RowId(work.Item), media_type = work.Media.Type }).ToArray());
                        await Navigation.PopModalAsync();
                        await Open();
                    }, true);
                    int limit = 24;
                    void Choices()
                    {
                        choices.Clear();
                        var matches = collection.Where(w => w.Title.Contains(input.Text ?? "", StringComparison.CurrentCultureIgnoreCase)).ToList();
                        foreach (var work in matches.Take(limit))
                        {
                            bool saved = existing.Contains(RowId(work.Item));
                            var check = new CheckBox { IsChecked = saved || chosen.Contains(work), IsEnabled = !saved, Color = Cyan };
                            check.CheckedChanged += (_, e) => { if (e.Value) chosen.Add(work); else chosen.Remove(work); submit.Text = $"Adicionar ({chosen.Count})"; };
                            var entry = new Grid { ColumnDefinitions = { new(45), new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 12 };
                            entry.Add(Picture(work.Cover, 62, 45));
                            entry.Add(Stack(OneLine(work.Title, 14, White, true), Text(saved ? "Adicionado" : work.Media.Label, 12, Muted)), 1);
                            entry.Add(check, 2);
                            choices.Add(entry);
                        }
                        if (matches.Count > limit) choices.Add(Button("Mostrar mais", () => { limit += 24; Choices(); return Task.CompletedTask; }));
                        if (matches.Count == 0) choices.Add(Text("Nenhuma obra encontrada.", 14, Muted));
                    }
                    input.TextChanged += (_, _) => { limit = 24; Choices(); };
                    Choices();
                    Modal(Stack(Heading("Adicionar à Lista", 21), SearchBox(input), submit, choices));
                    return Task.CompletedTask;
                }, true));
                section.Add(results);
                Filter();
            }
        }
    }
}
