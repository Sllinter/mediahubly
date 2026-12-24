namespace MediaHubly;

// Breakpoints and gaps from the library's responsive grid, in device-independent units.
internal readonly record struct LibraryLayout(double WindowWidth)
{
    public int Columns => WindowWidth switch { >= 1536 => 6, >= 1280 => 5, >= 1024 => 4, >= 640 => 3, _ => 2 };
    public bool Small => WindowWidth < 640;
    public bool Mobile => WindowWidth < 768;
    public bool Inline => WindowWidth >= 1280;
    public int Gap => Mobile ? Small ? 12 : 16 : 24;
    public int Inset => Mobile ? Small ? 12 : 16 : 32;
    public int Band => Columns * 2 + (Mobile ? 0 : 1);
    public double CellWidth(double width) => Math.Max(1, (width - (Columns - 1) * Gap) / Columns);
    public double CoverHeight(double width) => (CellWidth(width) - 2) * 4 / 3;
    public double RowHeight(double width) => Math.Max(Small ? 220 : 350, CoverHeight(width) + (Small ? 82 : 106));
    // One partial row plus a buffer row on each side. Consecutive indices never share a slot.
    public int Capacity(double width, double viewport) => Columns * ((int)Math.Ceiling(viewport / (RowHeight(width) + Gap)) + 3);
    public static int Slot(int position, int capacity) => position % capacity;
    public double Height(double width, int count) => Math.Max(0, ((count + Columns - 1) / Columns) * (RowHeight(width) + Gap) - Gap);

    public (int Start, int End) Visible(double width, int count, double offset, double viewport)
    {
        var step = RowHeight(width) + Gap;
        var first = Math.Max(0, (int)Math.Floor(offset / step) - 1);
        var last = Math.Max(0, (int)Math.Ceiling((offset + viewport) / step) + 1);
        return (Math.Min(count, first * Columns), Math.Min(count, last * Columns));
    }
}

internal static class LibraryRules
{
    public static string Badge(string status) => status.ToUpperInvariant() switch
    {
        "COMPLETED" => "FINALIZADO", "PLAYING" => "JOGANDO", "WATCHING" => "ASSISTINDO",
        "READING" => "LENDO", "DROPPED" => "ABANDONADO", "PAUSED" => "PAUSADO",
        "PLATINUM" => "PLATINADO", "QUERO JOGAR" or "QUERO LER" or "QUERO ASSISTIR" => "WISHLIST",
        var other => other
    };

    public static bool Matches(string status, string choice) => MatchesBadge(Badge(status), choice.ToUpperInvariant());
    public static bool MatchesBadge(string label, string choice) =>
        choice == "TODOS" || label == choice
        || choice == "FINALIZADO" && label is "ZERADO" or "ASSISTIDO" or "LIDO" or "PLATINADO";

    public static string Thumbnail(string source)
    {
        const string tmdb = "https://image.tmdb.org/t/p/original/";
        const string rawg = "https://media.rawg.io/media/";
        if (source.StartsWith(tmdb, StringComparison.Ordinal))
            return "https://image.tmdb.org/t/p/w500/" + source[tmdb.Length..];
        if (source.StartsWith(rawg, StringComparison.Ordinal) && !source.StartsWith(rawg + "resize/", StringComparison.Ordinal))
            return rawg + "resize/420/-/" + source[rawg.Length..];
        return source;
    }
}
