using UniversalBeacon.Sample.Services;

namespace UniversalBeacon.Sample;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
        UserAppTheme = AppSettings.Current.Theme;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // The sizes only apply to desktop platforms.
        return new Window(new AppShell())
        {
            Title = "Universal Beacon",
            Width = 960,
            Height = 800,
            MinimumWidth = 400,
            MinimumHeight = 500
        };
    }
}
