using System.Text.Json.Nodes;
using static MediaHubly.Backend;

namespace MediaHubly;

internal partial class HubPage
{
    private async Task<Dictionary<string, JsonObject>> People(IEnumerable<JsonObject> rows, string key = "user_id")
    {
        var ids = rows.Select(i => Value(i, key)).Where(s => Guid.TryParse(s, out _)).Distinct().ToArray();
        if (ids.Length == 0) return [];
        var profiles = await api.Select("profiles", "select=id,name,avatar_url&id=in.(" + string.Join(",", ids) + ")");
        return profiles.ToDictionary(RowId);
    }
    private async Task Notify(string user, string type, string? post = null)
    {
        if (user == api.UserId) return;
        try { await api.Insert("notifications", new { user_id = user, actor_id = api.UserId, type, post_id = post }); }
        catch (HttpRequestException) { /* A failed notification must not repeat a post or follow. */ }
    }
    private static View Person(JsonObject? profile, string subtitle)
    {
        var name = Value(profile, "name", "Usuário");
        View icon = Optional(Value(profile, "avatar_url")) is string url
            ? Picture(url, 44, 44) : Panel(Text(name.Length > 0 ? name[..1].ToUpper() : "•", 18, Cyan, true), new Thickness(14, 8));
        var grid = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 12 };
        grid.Add(icon);
        grid.Add(Stack(OneLine(name, 15, White, true), OneLine(subtitle, 12, Muted)), 1);
        return grid;
    }
    private static string When(JsonObject row) => DateTimeOffset.TryParse(Value(row, "created_at"), out var date) ? date.ToLocalTime().ToString("dd/MM/yyyy · HH:mm") : "";
    private async Task Feed(int request)
    {
        Header("Feed", "Veja o que a comunidade está acompanhando.");
        var draft = Multiline("O que você está assistindo, lendo ou jogando?");
        body.Add(Panel(Stack(draft, Button("Publicar", async () =>
        {
            if (Optional(draft.Text) is not string content) return;
            await api.Insert("user_posts", new { user_id = api.UserId, content });
            draft.Text = "";
            await Navigate(2);
        }, true))));
        var feed = Stack();
        body.Add(feed);
        int offset = 0;
        async Task Load()
        {
            var posts = await api.Select("user_posts", $"select=*&order=created_at.desc,id.desc&limit=10&offset={offset}");
            if (request != revision) return;
            if (posts.Count == 0) { feed.Add(Text("Fim do feed", 14, Muted)); return; }
            var authors = await People(posts);
            var liked = (await api.Select("post_likes", "select=post_id&" + api.Own + "&post_id=in.(" + string.Join(",", posts.Select(RowId)) + ")")).Select(i => Value(i, "post_id")).ToHashSet();
            foreach (var post in posts)
            {
                var user = Value(post, "user_id");
                var id = RowId(post);
                var card = Stack(Person(authors.GetValueOrDefault(user), When(post)), Text(Value(post, "content"), 16));
                if (Optional(Value(post, "image_url")) is string image) card.Add(Picture(image, 250));
                var comments = Stack();
                comments.IsVisible = false;
                async Task Comments()
                {
                    var rows = await api.All("post_comments", "select=*&post_id=eq." + id + "&order=created_at.asc,id.asc");
                    var names = await People(rows);
                    comments.Clear();
                    foreach (var row in rows)
                    {
                        comments.Add(Text(Value(names.GetValueOrDefault(Value(row, "user_id")), "name", "Usuário"), 13, Cyan, true));
                        comments.Add(Text(Value(row, "content")));
                    }
                    var entry = Field("Comentar…");
                    comments.Add(Pair(entry, Button("Enviar", async () =>
                    {
                        if (Optional(entry.Text) is not string content) return;
                        await api.Insert("post_comments", new { post_id = id, user_id = api.UserId, content });
                        entry.Text = "";
                        await Notify(user, "comment", id);
                        await Comments();
                    }, true)));
                }
                bool active = liked.Contains(id);
                int count = (int)Number(post, "likes_count");
                string LikeText() => (active ? "♥ " : "♡ ") + count;
                Button? like = null;
                like = Button(LikeText(), async () =>
                {
                    if (active) await api.Delete("post_likes", api.Own + "&post_id=eq." + id);
                    else { await api.Insert("post_likes", new { post_id = id, user_id = api.UserId }); await Notify(user, "like", id); }
                    count = Math.Max(0, count + (active ? -1 : 1));
                    active = !active;
                    like!.Text = LikeText();
                });
                card.Add(Row(like, Button("Comentários", async () =>
                {
                    if (!comments.IsVisible) await Comments();
                    comments.IsVisible = !comments.IsVisible;
                })));
                card.Add(comments);
                feed.Add(Panel(card));
            }
            offset += posts.Count;
            if (posts.Count == 10)
            {
                Button? more = null;
                more = Button("Carregar mais", async () => { await Load(); feed.Remove(more!); });
                feed.Add(more);
            }
        }
        await Load();
    }
    private async Task Lists(int request)
    {
        Header("Minhas listas", "Reúna títulos da sua biblioteca em coleções.");
        var name = Field("Nome da lista");
        var description = Field("Descrição (opcional)");
        body.Add(Panel(Stack(name, description, Button("Criar lista", async () =>
        {
            if (Optional(name.Text) is not string title) return;
            await api.Insert("custom_lists", new { user_id = api.UserId, name = title, description = Optional(description.Text) });
            await Navigate(3);
        }, true))));
        var lists = await api.All("custom_lists", "select=*&" + api.Own + "&order=created_at.desc,id.asc");
        if (request != revision) return;
        if (lists.Count == 0) { body.Add(Text("Crie sua primeira lista para começar.", 14, Muted)); return; }
        var library = await Task.WhenAll(MediaKind.All.Select(api.Library));
        if (request != revision) return;
        var groups = library.SelectMany((rows, index) => rows.Select(row => (Media: MediaKind.All[index], Item: row))).ToList();
        var byId = groups.ToDictionary(g => RowId(g.Item));
        foreach (var list in lists)
        {
            string id = RowId(list);
            var section = Stack();
            var title = Text(Value(list, "name"), 19, bold: true);
            var card = Stack(Pair(title, Button("Abrir", async () =>
            {
                if (section.Count > 0) section.Clear();
                else await Open();
            })), Text(Value(list, "description"), 13, Muted), section);
            async Task Open()
            {
                var rows = await api.All("custom_list_items", "select=*&list_id=eq." + id + "&order=added_at.asc,id.asc");
                var selectedIds = rows.Select(r => Value(r, "media_entry_id")).ToHashSet();
                section.Clear();
                section.Add(Text($"{rows.Count} títulos", 14, Cyan, true));
                foreach (var row in rows)
                {
                    byId.TryGetValue(Value(row, "media_entry_id"), out var group);
                    var name = group.Item == null ? "Título indisponível" : MediaKind.Title(group.Item);
                    var info = Stack(OneLine(name, 14, White, true), Text(group.Media?.Label ?? "", 12, Muted));
                    if (group.Item != null) info.Insert(0, Picture(MediaKind.Cover(group.Item), 78, 54));
                    section.Add(Pair(info, Button("Remover", async () =>
                    {
                        await api.Delete("custom_list_items", "id=eq." + RowId(row) + "&list_id=eq." + id);
                        await Open();
                    })));
                }
                var query = Field("Buscar na biblioteca");
                var matches = Stack();
                void Search()
                {
                    matches.Clear();
                    var choices = groups.Where(g => !selectedIds.Contains(RowId(g.Item)) && MediaKind.Title(g.Item).Contains(query.Text ?? "", StringComparison.CurrentCultureIgnoreCase));
                    foreach (var group in choices.Take(12))
                        matches.Add(Pair(Stack(OneLine(MediaKind.Title(group.Item)), Text(group.Media.Label, 12, Muted)), Button("Adicionar", async () =>
                        {
                            await api.Insert("custom_list_items", new { list_id = id, media_entry_id = RowId(group.Item), media_type = group.Media.Type });
                            await Open();
                        })));
                }
                query.TextChanged += (_, _) => Search();
                section.Add(query); section.Add(matches); Search();
                section.Add(Button("Excluir lista", async () =>
                {
                    if (!await DisplayAlertAsync("Excluir lista", Value(list, "name"), "Excluir", "Cancelar")) return;
                    await api.Delete("custom_lists", "id=eq." + id + "&" + api.Own);
                    await Navigate(3);
                }));
            }
            body.Add(Panel(card));
        }
    }
    private async Task Profile(int request)
    {
        Header("Meu perfil", api.Email);
        var profile = (await api.Select("profiles", "select=*&id=eq." + api.UserId)).FirstOrDefault();
        var collections = await Task.WhenAll(MediaKind.All.Select(api.Library));
        if (request != revision) return;
        var name = Field("Nome", Value(profile, "name"));
        var bio = Multiline("Sobre mim", Value(profile, "bio"));
        var avatar = Field("URL do avatar", Value(profile, "avatar_url"));
        if (Optional(Value(profile, "banner_url")) is string banner) body.Add(Picture(banner, 145));
        body.Add(Person(profile, Value(profile, "bio")));
        body.Add(Stats(collections.Select((rows, i) => (MediaKind.All[i].Label, rows.Count.ToString())).ToArray()));
        var all = collections.SelectMany(rows => rows).ToList();
        var following = (await api.All("user_follows", "select=following_id&follower_id=eq." + api.UserId + "&order=following_id")).Select(r => Value(r, "following_id")).ToHashSet();
        var followers = await api.All("user_follows", "select=follower_id&following_id=eq." + api.UserId + "&order=follower_id");
        if (request != revision) return;
        body.Add(Stats(("Concluídos", all.Count(MediaKind.Done).ToString()), ("Seguidores", followers.Count.ToString()), ("Seguindo", following.Count.ToString())));
        body.Add(Panel(Stack(name, bio, avatar, Button("Salvar perfil", async () =>
        {
            if (Optional(name.Text) == null) throw new Exception("Informe seu nome.");
            await api.Upsert("profiles", new { id = api.UserId, name = name.Text.Trim(), bio = Optional(bio.Text), avatar_url = Optional(avatar.Text), updated_at = DateTimeOffset.UtcNow });
            await Navigate(4);
        }, true))));
        var query = Field("Encontrar pessoas");
        var results = Stack();
        async Task Search()
        {
            var rows = await api.Select("profiles", "select=id,name,bio,avatar_url&name=ilike.*" + Encode(query.Text?.Trim() ?? "") + "*&id=neq." + api.UserId + "&limit=20");
            results.Clear();
            if (rows.Count == 0) results.Add(Text("Nenhuma pessoa encontrada."));
            foreach (var person in rows)
            {
                string id = RowId(person);
                bool follows = following.Contains(id);
                results.Add(Pair(Person(person, Value(person, "bio")), Button(follows ? "Deixar de seguir" : "Seguir", async () =>
                {
                    if (follows) { await api.Delete("user_follows", "follower_id=eq." + api.UserId + "&following_id=eq." + id); following.Remove(id); }
                    else { await api.Insert("user_follows", new { follower_id = api.UserId, following_id = id }); following.Add(id); await Notify(id, "follow"); }
                    await Search();
                }, !follows)));
            }
        }
        body.Add(Panel(Stack(Pair(query, Button("Buscar", Search)), results)));
        var notes = await api.Select("notifications", "select=*&" + api.Own + "&order=created_at.desc&limit=50");
        var actors = await People(notes, "actor_id");
        if (request != revision) return;
        body.Add(Text("Notificações", 20, bold: true));
        if (notes.Count == 0) body.Add(Text("Nenhuma notificação.", 14, Muted));
        if (notes.Any(n => n["is_read"]?.GetValue<bool>() != true))
            body.Add(Button("Marcar como lidas", async () => { await api.Update("notifications", api.Own + "&is_read=eq.false", new { is_read = true }); await Navigate(4); }));
        foreach (var note in notes)
        {
            string actor = Value(actors.GetValueOrDefault(Value(note, "actor_id")), "name", "Alguém");
            string action = Value(note, "type") switch { "follow" => " começou a seguir você.", "like" => " curtiu seu post.", "comment" => " comentou no seu post.", _ => " interagiu com você." };
            body.Add(Panel(Stack(Text(Value(note, "message", Value(note, "title", actor + action)), 14, note["is_read"]?.GetValue<bool>() == true ? Muted : Cyan), Text(When(note), 12, Muted))));
        }
    }
}
