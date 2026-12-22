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
    private async Task Posts(int request)
    {
        body.Add(Link("← Atividades dos seus amigos", () => Navigate(2), Cyan));
        Header("Publicações", "Comunidade");
        var draft = Multiline("O que você está assistindo, lendo ou jogando?");
        body.Add(Panel(Stack(draft, Button("Publicar", async () =>
        {
            if (Optional(draft.Text) is not string content) return;
            await api.Insert("user_posts", new { user_id = api.UserId, content });
            draft.Text = "";
            await Navigate(8);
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
    private async Task Notifications(int request)
    {
        var notes = await api.Select("notifications", "select=*&" + api.Own + "&order=created_at.desc&limit=50");
        var actors = await People(notes, "actor_id");
        if (request != revision) return;
        body.Add(Text("Notificações", 20, bold: true));
        if (notes.Count == 0) body.Add(Text("Nenhuma notificação.", 14, Muted));
        if (notes.Any(n => n["is_read"]?.GetValue<bool>() != true))
            body.Add(Button("Marcar como lidas", async () => { await api.Update("notifications", api.Own + "&is_read=eq.false", new { is_read = true }); await Navigate(7); }));
        foreach (var note in notes)
        {
            string actor = Value(actors.GetValueOrDefault(Value(note, "actor_id")), "name", "Alguém");
            string action = Value(note, "type") switch { "follow" => " começou a seguir você.", "like" => " curtiu seu post.", "comment" => " comentou no seu post.", _ => " interagiu com você." };
            body.Add(Panel(Stack(Text(Value(note, "message", Value(note, "title", actor + action)), 14, note["is_read"]?.GetValue<bool>() == true ? Muted : Cyan), Text(When(note), 12, Muted))));
        }
    }
}
