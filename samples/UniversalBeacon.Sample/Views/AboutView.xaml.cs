using System.Reflection;
using UniversalBeacon.Library.Core.Entities;

namespace UniversalBeacon.Sample.Views;

public partial class AboutView : ContentView
{
    public AboutView()
    {
        InitializeComponent();
        VersionLabel.Text = $"Library version {GetLibraryVersion()}";
    }

    /// <summary>
    /// Version of the Universal Beacon Library, without the commit hash that the build appends.
    /// </summary>
    private static string GetLibraryVersion()
    {
        var assembly = typeof(Beacon).Assembly;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                      ?? assembly.GetName().Version?.ToString()
                      ?? "unknown";
        return version.Split('+')[0];
    }

    private async void OnLinkClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: string url }) return;

        var isOpened = false;
        try
        {
            isOpened = await Launcher.Default.OpenAsync(url);
        }
        catch (Exception)
        {
            // No app to open links - show the address instead.
        }
        LinkErrorLabel.IsVisible = !isOpened;
        LinkErrorLabel.Text = $"Could not open {url}";
    }
}
