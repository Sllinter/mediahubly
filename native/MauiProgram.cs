using Microsoft.Extensions.Logging;

namespace MediaHubly;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureMauiHandlers(handlers => handlers.AddHandler<LibraryCover, LibraryCover.CoverHandler>())
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("lucide.ttf", "Lucide");
                fonts.AddFont("Inter_400Regular.ttf", "Inter");
                fonts.AddFont("Inter_700Bold.ttf", "InterBold");
                fonts.AddFont("Inter_900Black.ttf", "Black");

            });

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
