using MediaHubly;

// Run with dotnet run --project tests/Library. No account or external services required.
static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

(int Width, int Columns, int Gap, int Inset)[] cases =
[
    (320,2,12,12), (390,2,12,12), (639,2,12,12), (640,3,16,16),
    (767,3,16,16), (768,3,24,32), (1023,3,24,32), (1024,4,24,32),
    (1279,4,24,32), (1280,5,24,32), (1535,5,24,32), (1536,6,24,32),
    (1920,6,24,32), (2560,6,24,32)
];
foreach (var (window, columns, gap, inset) in cases)
{
    var layout = new LibraryLayout(window);
    var width = Math.Min(1920, window) - 2 * inset;
    Check(layout.Columns == columns && layout.Gap == gap && layout.Inset == inset, $"Breakpoint {window}");
    Check(layout.Mobile == (window < 768) && layout.Inline == (window >= 1280), $"Controls {window}");
    var cell = layout.CellWidth(width);
    Check(Math.Abs(cell * columns + gap * (columns - 1) - width) < .01, $"Grid {window}");
    Check(Math.Abs((cell - 2) / layout.CoverHeight(width) - .75) < .001, $"Cover {window}");
    foreach (var count in new[] { 1, columns, columns + 1, 25, 10001 })
    {
        double height = layout.Height(width, count);
        var step = layout.RowHeight(width) + gap;
        Check(Math.Abs(height + gap - Math.Ceiling((double)count / columns) * step) < .001, "Height");
        foreach (double viewport in new[] { 480, 800, 1392 })
        {
            foreach (double y in new[] { -440, 0, 35, height / 2, Math.Max(0, height - viewport) })
            {
                var (start, end) = layout.Visible(width, count, y, viewport);
                Check(start >= 0 && end <= count && end > start, $"Visible {window}, {count}, {y}");
                Check(end - start <= layout.Capacity(width, viewport), "Overscan");
                for (int i = 0; i < count; i += columns)
                {
                    double top = i / columns * step;
                    if (top + step - gap > y && top < y + viewport)
                        Check(start <= i && end >= Math.Min(i + columns, count), "Missing row");
                }
            }
            var bottom = layout.Visible(width, count, height - viewport, viewport);
            Check(bottom.End == count, "Missing expand card");
        }
    }
}
foreach (var status in new[] { "Completed", "Zerado", "Assistido", "Lido", "Platinum", "Finalizado", "Platinado" })
    Check(LibraryRules.Matches(status, "Finalizado"), status);
foreach (var (status, choice) in new[] { ("playing","Jogando"), ("Watching","Assistindo"), ("Reading","Lendo"),
    ("Paused","Pausado"), ("Dropped","Abandonado"), ("Quero ler","Wishlist"), ("Quero jogar","Wishlist"),
    ("Quero assistir","Wishlist"), ("Wishlist","Wishlist") })
{
    Check(LibraryRules.Matches(status, choice), status);
    Check(!LibraryRules.Matches(status, "Finalizado"), status);
}
Check(LibraryRules.Matches("Platinum", "Platinado") && !LibraryRules.Matches("Zerado", "Platinado"), "Platinum");
Check(LibraryRules.Matches("", "Todos"), "Unclassified");
Console.WriteLine($"OK · {cases.Length} widths · 3 viewport heights · up to 10,001 cards · status aliases");
LibraryPerformance.Run();
await CoverTests.Run();
