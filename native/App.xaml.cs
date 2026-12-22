namespace MediaHubly;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        UserAppTheme = AppTheme.Dark;
    }
    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(new HubPage()) { Title = "MediaHubly" };
#if WINDOWS
        window.MinimumWidth = 520;
        window.MinimumHeight = 600;
        window.Width = 1200;
        window.Height = 820;
#endif
        return window;
    }
}
