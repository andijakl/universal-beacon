using UniversalBeacon.Sample.Services;

namespace UniversalBeacon.Sample.Views;

public partial class SettingsView : ContentView
{
    public SettingsView()
    {
        InitializeComponent();
        BindingContext = AppSettings.Current;
    }
}
