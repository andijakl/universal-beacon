using CommunityToolkit.Mvvm.ComponentModel;

namespace UniversalBeacon.Sample.Services;

/// <summary>
/// User settings of the app: what to display, and for how long. Changes are saved immediately.
/// </summary>
public partial class AppSettings : ObservableObject
{
    /// <summary>
    /// Lowest value of the signal strength setting - no devices are hidden.
    /// </summary>
    public const double AnySignalStrength = -100;

    /// <summary>
    /// Timeouts in the order of the options shown in the settings. Null: never remove devices.
    /// </summary>
    private static readonly TimeSpan?[] DeviceTimeouts =
        [TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), null];

    /// <summary>
    /// Shared instance, so that the data templates can bind to the settings.
    /// </summary>
    public static AppSettings Current { get; } = new();

    private AppSettings()
    {
    }

    [ObservableProperty]
    public partial bool ShowAddress { get; set; } = Preferences.Default.Get(nameof(ShowAddress), true);

    [ObservableProperty]
    public partial bool ShowLastSeen { get; set; } = Preferences.Default.Get(nameof(ShowLastSeen), true);

    [ObservableProperty]
    public partial bool ShowServiceUuids { get; set; } = Preferences.Default.Get(nameof(ShowServiceUuids), true);

    [ObservableProperty]
    public partial bool ShowManufacturerData { get; set; } = Preferences.Default.Get(nameof(ShowManufacturerData), true);

    [ObservableProperty]
    public partial bool ShowServiceData { get; set; } = Preferences.Default.Get(nameof(ShowServiceData), true);

    /// <summary>
    /// Hide devices with a weaker signal, in dBm.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MinimumRssiText))]
    public partial double MinimumRssi { get; set; } = Preferences.Default.Get(nameof(MinimumRssi), AnySignalStrength);

    /// <summary>
    /// Index of the selected option in the list of device timeouts.
    /// </summary>
    [ObservableProperty]
    public partial int DeviceTimeoutIndex { get; set; } = Preferences.Default.Get(nameof(DeviceTimeoutIndex), 1);

    /// <summary>
    /// Index of the selected theme: system, light, dark.
    /// </summary>
    [ObservableProperty]
    public partial int ThemeIndex { get; set; } = Preferences.Default.Get(nameof(ThemeIndex), 0);

    public bool IsSignalFilterActive => MinimumRssi > AnySignalStrength;

    public string MinimumRssiText => IsSignalFilterActive ? $"{MinimumRssi:0} dBm or stronger" : "Any";

    /// <summary>
    /// Devices that have not been seen for this time are removed from the list. Null: never.
    /// </summary>
    public TimeSpan? DeviceTimeout =>
        DeviceTimeoutIndex >= 0 && DeviceTimeoutIndex < DeviceTimeouts.Length
            ? DeviceTimeouts[DeviceTimeoutIndex]
            : TimeSpan.FromMinutes(1);

    public AppTheme Theme => ThemeIndex switch
    {
        1 => AppTheme.Light,
        2 => AppTheme.Dark,
        _ => AppTheme.Unspecified
    };

    partial void OnShowAddressChanged(bool value) => Preferences.Default.Set(nameof(ShowAddress), value);

    partial void OnShowLastSeenChanged(bool value) => Preferences.Default.Set(nameof(ShowLastSeen), value);

    partial void OnShowServiceUuidsChanged(bool value) => Preferences.Default.Set(nameof(ShowServiceUuids), value);

    partial void OnShowManufacturerDataChanged(bool value) => Preferences.Default.Set(nameof(ShowManufacturerData), value);

    partial void OnShowServiceDataChanged(bool value) => Preferences.Default.Set(nameof(ShowServiceData), value);

    partial void OnMinimumRssiChanged(double value) => Preferences.Default.Set(nameof(MinimumRssi), value);

    partial void OnDeviceTimeoutIndexChanged(int value)
    {
        // Pickers report -1 while they have no selection.
        if (value >= 0) Preferences.Default.Set(nameof(DeviceTimeoutIndex), value);
    }

    partial void OnThemeIndexChanged(int value)
    {
        if (value < 0) return;
        Preferences.Default.Set(nameof(ThemeIndex), value);
        if (Application.Current != null) Application.Current.UserAppTheme = Theme;
    }
}
