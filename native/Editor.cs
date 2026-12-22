using System.Text.Json.Nodes;
using static MediaHubly.Backend;

namespace MediaHubly;

internal partial class HubPage
{
    private void Edit(Work work, bool adding = false)
    {
        var item = work.Item;
        var media = work.Media;
        var initial = Optional(work.Status) ?? "Wishlist";
        var status = Pick("Status", media.Statuses.Append(initial).Distinct(), initial);
        var review = Multiline("Escreva o que você achou...", Value(item, "review"));
        review.MaxLength = Math.Max(500, review.Text.Length);
        var fields = Stack(Heading(work.Title, 22), Text("STATUS", 12, Muted, true), status);
        int rating = (int)work.Rating;
        var ratingLabel = Text("", 14, Cyan, true);
        var stars = new Grid();
        void Rate(int selectedRating)
        {
            rating = selectedRating;
            ratingLabel.Text = rating == 0 ? "Sem nota" : $"{rating}/10";
            foreach (var star in stars.Children.OfType<Button>())
                star.TextColor = Grid.GetColumn(star) < rating ? Color.FromArgb("#FFD700") : Color.FromArgb("#4B5563");
        }
        for (int index = 0; index < 10; index++)
        {
            int score = index + 1;
            var star = Link("★", () => { Rate(score == rating ? 0 : score); return Task.CompletedTask; }, Yellow, PageWidth > 430 ? 22 : 17);
            star.FontFamily = null;
            star.MinimumWidthRequest = 0;
            star.Padding = 0;
            star.HeightRequest = 44;
            SemanticProperties.SetDescription(star, $"Nota {score}");
            stars.ColumnDefinitions.Add(new(GridLength.Star));
            stars.Add(star, index);
        }
        Rate(rating);
        fields.Add(Pair(Text("SUA AVALIAÇÃO", 12, Muted, true), ratingLabel));
        fields.Add(Panel(stars, 2));
        DatePicker DateField(string field) => new()
        {
            Date = DateTime.TryParse(Value(item, field), out var date) ? date.Date : null,
            Format = "dd/MM/yyyy",
            TextColor = White,
            BackgroundColor = Raised,
            MaximumDate = DateTime.Today
        };
        View DateInput(string title, DatePicker picker) => Stack(Text(title, 12, Muted, true), Pair(picker, IconAction("\ue1b2", "Limpar data", () => { picker.Date = null; return Task.CompletedTask; })));
        var start = DateField("start_date");
        var finish = DateField("finish_date");
        var automatic = item["finish_date_auto"]?.GetValue<bool>() == true;
        finish.DateSelected += (_, _) => automatic = false;
        status.SelectedIndexChanged += (_, _) =>
        {
            if (Normalize(status.SelectedItem?.ToString() ?? "") is "Finalizado" or "Platinado" && finish.Date == null)
            {
                finish.Date = DateTime.Today;
                automatic = true;
            }
        };
        if (media.Type != "movie") fields.Add(DateInput("DATA DE INÍCIO", start));
        fields.Add(DateInput(media.Type == "movie" ? "ASSISTIDO EM" : "DATA DE TÉRMINO", finish));
        var numbers = new Dictionary<string, Entry>();
        void Numeric(string key, string title)
        {
            var entry = Field(title, Value(item, key, key == "pages_read" ? Value(item, "current_page") : ""), Keyboard.Numeric);
            numbers.Add(key, entry);
            fields.Add(Stack(Text(title.ToUpperInvariant(), 12, Muted, true), entry));
        }
        if (media.Type == "series") { Numeric("current_season", "Temporada"); Numeric("current_episode", "Episódio"); }
        if (media.Type == "game") Numeric("hours_played", "Horas jogadas");
        if (media.Type == "book") { Numeric("pages_read", "Páginas lidas"); Numeric("total_pages", "Total de páginas"); }
        fields.Add(Text("ANÁLISE / NOTAS PESSOAIS", 12, Muted, true));
        fields.Add(review);
        fields.Add(Button(adding ? "Adicionar à Biblioteca" : "Salvar alterações", async () =>
        {
            var patch = adding ? item.DeepClone().AsObject() : new JsonObject();
            patch["status"] = status.SelectedItem?.ToString();
            patch["review"] = Optional(review.Text);
            patch["user_rating"] = rating > 0 ? rating : null;
            patch["finish_date"] = finish.Date?.ToString("yyyy-MM-dd");
            patch["finish_date_auto"] = automatic;
            if (media.Type != "movie") patch["start_date"] = start.Date?.ToString("yyyy-MM-dd");
            if (adding || initial != status.SelectedItem?.ToString()) patch["status_marked_at"] = DateTimeOffset.UtcNow;
            foreach (var (key, entry) in numbers)
            {
                if (Optional(entry.Text) == null) patch[key] = null;
                else if (int.TryParse(entry.Text, out int n) && n >= 0) patch[key] = n;
                else if (key == "hours_played" && decimal.TryParse(entry.Text.Replace(',', '.'), System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var hours) && hours >= 0) patch[key] = hours;
                else throw new Exception("Confira o valor de " + entry.Placeholder);
            }
            if (media.Type == "game" && (adding || initial != status.SelectedItem?.ToString())) patch["platinum_earned"] = status.SelectedItem?.ToString() == "Platinado";
            if (media.Type == "book") patch["current_page"] = patch["pages_read"]?.DeepClone();
            if (adding) await api.Insert(media.Table, patch);
            else await api.Update(media.Table, "id=eq." + RowId(item) + "&" + api.Own, patch);
            await Navigation.PopModalAsync();
            if (adding) await Go(0);
            else await Navigate(selected);
        }, true));
        if (!adding)
        {
            fields.Add(Link("Excluir", async () =>
            {
                if (!await Navigation.ModalStack.Last().DisplayAlertAsync("Tem certeza?", "Isso excluirá permanentemente " + work.Title + " da sua biblioteca.", "Excluir", "Cancelar")) return;
                await api.Delete(media.Table, "id=eq." + RowId(item) + "&" + api.Own);
                await Navigation.PopModalAsync();
                await Navigate(selected);
            }, Coral));
        }
        Modal(fields);
    }
    private void EditProfile()
    {
        var name = Field("Seu nome", Value(account, "name"));
        var bio = Multiline("Conte um pouco sobre você...", Value(account, "bio"));
        var avatar = Field("URL da foto de perfil", Value(account, "avatar_url"));
        var form = Stack(Heading("Editar Perfil", 24), Text("Personalize como você aparece para os outros.", 14, Muted),
            Center(Avatar(account, 94)), Text("Foto de Perfil"), avatar, Text("Nome de Exibição"), name, Text("Bio"), bio);
        form.Add(Button("Salvar alterações", async () =>
        {
            if (Optional(name.Text) == null) throw new Exception("Informe seu nome.");
            await api.Upsert("profiles", new { id = api.UserId, name = name.Text.Trim(), bio = Optional(bio.Text), avatar_url = Optional(avatar.Text), updated_at = DateTimeOffset.UtcNow });
            account = null;
            await Navigation.PopModalAsync();
            await Navigate(selected);
        }, true));
        Modal(form);
    }
}
