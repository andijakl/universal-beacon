using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UniversalBeacon.Library.Core.Entities;
using UniversalBeacon.Library.Core.Interfaces;
using UniversalBeacon.Library.Core.Interop;
using UniversalBeacon.Sample.Services;

namespace UniversalBeacon.Sample.ViewModels;

public partial class MainViewModel : ObservableObject
{
    /// <summary>
    /// The signal strength fluctuates constantly. Devices that are already shown may get weaker than
    /// the minimum signal strength by this value (in dB), so that they don't flicker in and out of the list.
    /// </summary>
    private const double RssiTolerance = 6;

    private readonly BeaconManager _beaconManager;
    private readonly IDispatcherTimer? _staleDeviceTimer;

    /// <summary>
    /// All known devices, with a sequence number to show them in the order they were found.
    /// </summary>
    private readonly Dictionary<Beacon, long> _trackedBeacons = [];
    private long _nextSequenceNumber;
    private TypeFilter _selectedTypeFilter;

    public MainViewModel(BeaconManager beaconManager, IBluetoothPacketProvider provider)
    {
        _beaconManager = beaconManager;
        provider.WatcherStopped += (_, error) => MainThread.BeginInvokeOnMainThread(() => OnWatcherStopped(error));

        TypeFilters =
        [
            new TypeFilter("All", _ => true) { IsSelected = true },
            // Eddystone includes Find Hub accessories.
            new TypeFilter("Beacons", type => type != Beacon.BeaconTypeEnum.Unknown),
            new TypeFilter("iBeacon", type => type == Beacon.BeaconTypeEnum.iBeacon),
            new TypeFilter("Eddystone", type => type == Beacon.BeaconTypeEnum.Eddystone),
            new TypeFilter("Other", type => type == Beacon.BeaconTypeEnum.Unknown)
        ];
        _selectedTypeFilter = TypeFilters[0];

        // The beacon manager modifies its collection on the UI thread (see MauiProgram).
        _beaconManager.BluetoothBeacons.CollectionChanged += OnBeaconsCollectionChanged;
        Settings.PropertyChanged += OnSettingsPropertyChanged;

        // Most phones, laptops and headphones change their Bluetooth address regularly for privacy,
        // so without removing devices that are no longer seen, the list would keep growing.
        _staleDeviceTimer = Dispatcher.GetForCurrentThread()?.CreateTimer();
        if (_staleDeviceTimer != null)
        {
            _staleDeviceTimer.Interval = TimeSpan.FromSeconds(10);
            _staleDeviceTimer.Tick += (_, _) =>
            {
                if (Settings.DeviceTimeout is { } timeout) _beaconManager.RemoveStaleBeacons(timeout);
            };
        }
    }

    public AppSettings Settings => AppSettings.Current;

    /// <summary>
    /// Devices shown in the list - those that match all filters.
    /// </summary>
    public ObservableCollection<Beacon> VisibleBeacons { get; } = [];

    /// <summary>
    /// Device types to choose from. Exactly one is selected.
    /// </summary>
    public TypeFilter[] TypeFilters { get; }

    [ObservableProperty]
    public partial string? SearchText { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StartStopText), nameof(EmptyTitle), nameof(EmptyText))]
    public partial bool IsScanning { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = "Ready to scan";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDialogOpen), nameof(IsContentEnabled))]
    public partial bool IsSettingsOpen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDialogOpen), nameof(IsContentEnabled))]
    public partial bool IsAboutOpen { get; set; }

    public bool IsDialogOpen => IsSettingsOpen || IsAboutOpen;

    public bool IsContentEnabled => !IsDialogOpen;

    public string StartStopText => IsScanning ? "Stop scan" : "Start scan";

    public string Summary
    {
        get
        {
            var text = VisibleBeacons.Count == _trackedBeacons.Count
                ? $"{_trackedBeacons.Count} devices"
                : $"{VisibleBeacons.Count} of {_trackedBeacons.Count} devices";
            // Remind of the filter from the settings, as it isn't visible on the main page otherwise.
            return Settings.IsSignalFilterActive ? $"{text}, {Settings.MinimumRssiText}" : text;
        }
    }

    public bool IsListEmpty => VisibleBeacons.Count == 0;

    public string EmptyTitle =>
        _trackedBeacons.Count > 0 ? "No matching devices"
        : IsScanning ? "Looking for devices…"
        : "No devices yet";

    public string EmptyText =>
        _trackedBeacons.Count > 0 ? "None of the found devices match your search, the selected type and the minimum signal strength."
        : IsScanning ? "Beacons and other Bluetooth LE devices nearby show up here."
        : "Start the scan to find beacons and other Bluetooth LE devices nearby.";

    [RelayCommand]
    private async Task StartStopAsync()
    {
        if (IsScanning)
        {
            _beaconManager.Stop();
            SetScanning(false);
            Status = "Scan stopped";
            return;
        }

        if (!await BeaconPermissions.RequestAsync())
        {
            Status = "Permission to scan for Bluetooth devices was denied. On Android, allow nearby devices and precise location.";
            return;
        }

        SetScanning(true);
        Status = "Scanning…";
        _beaconManager.Start();
    }

    [RelayCommand]
    private void Clear() => _beaconManager.Clear();

    /// <summary>
    /// Export the devices shown in the list as JSON file and open the share dialog.
    /// </summary>
    /// <param name="anchor">The button that triggered the export - the share popover points to it on iPad and Mac.</param>
    [RelayCommand]
    private async Task ExportAsync(View? anchor)
    {
        var beacons = VisibleBeacons.ToList();
        if (beacons.Count == 0)
        {
            Status = "No devices to export yet";
            return;
        }

        try
        {
            var bounds = anchor == null ? Rect.Zero : BeaconExporter.GetBoundsOnPage(anchor);
            var path = await BeaconExporter.ShareAsync(beacons, bounds);
            Status = $"Exported {beacons.Count} devices to {path}";
        }
        catch (Exception ex)
        {
            Status = $"Export failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private void SelectType(TypeFilter filter)
    {
        _selectedTypeFilter = filter;
        foreach (var typeFilter in TypeFilters) typeFilter.IsSelected = typeFilter == filter;
        ApplyFilters();
    }

    [RelayCommand]
    private void OpenSettings() => IsSettingsOpen = true;

    [RelayCommand]
    private void OpenAbout() => IsAboutOpen = true;

    [RelayCommand]
    private void CloseDialog()
    {
        IsSettingsOpen = false;
        IsAboutOpen = false;
    }

    partial void OnSearchTextChanged(string? value) => ApplyFilters();

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.MinimumRssi)) ApplyFilters();
    }

    private void SetScanning(bool scanning)
    {
        IsScanning = scanning;
        // Keep the list as it is while not scanning.
        if (scanning) _staleDeviceTimer?.Start();
        else _staleDeviceTimer?.Stop();
    }

    private void OnBeaconsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Add:
                foreach (Beacon beacon in e.NewItems!)
                {
                    Track(beacon);
                    UpdateVisibility(beacon);
                }
                break;
            case NotifyCollectionChangedAction.Remove:
                foreach (Beacon beacon in e.OldItems!) Untrack(beacon);
                break;
            default:
                foreach (var beacon in _trackedBeacons.Keys.ToList()) Untrack(beacon);
                foreach (var beacon in _beaconManager.BluetoothBeacons)
                {
                    Track(beacon);
                    UpdateVisibility(beacon);
                }
                break;
        }
        UpdateCounts();
    }

    private void Track(Beacon beacon)
    {
        if (_trackedBeacons.TryAdd(beacon, _nextSequenceNumber++)) beacon.PropertyChanged += OnBeaconPropertyChanged;
    }

    private void Untrack(Beacon beacon)
    {
        if (!_trackedBeacons.Remove(beacon)) return;
        beacon.PropertyChanged -= OnBeaconPropertyChanged;
        VisibleBeacons.Remove(beacon);
    }

    private void OnBeaconPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not Beacon beacon) return;

        // Most properties only matter for the visibility if the corresponding filter is active.
        var isFilterAffected = e.PropertyName switch
        {
            // A device can be recognized as beacon after its first advertisement.
            nameof(Beacon.BeaconType) => true,
            nameof(Beacon.Rssi) => Settings.IsSignalFilterActive,
            // The timestamp changes with every advertisement, which can contain new data to search in.
            nameof(Beacon.Timestamp) or nameof(Beacon.LocalName) => !string.IsNullOrWhiteSpace(SearchText),
            _ => false
        };
        var visibilityChanged = isFilterAffected && UpdateVisibility(beacon);
        if (visibilityChanged || e.PropertyName == nameof(Beacon.BeaconType)) UpdateCounts();
    }

    private void ApplyFilters()
    {
        foreach (var beacon in _trackedBeacons.Keys) UpdateVisibility(beacon, rssiTolerance: 0);
        UpdateCounts();
    }

    /// <summary>
    /// Add the device to the visible devices or remove it, without touching the other ones -
    /// so that the list keeps its scroll position.
    /// </summary>
    /// <returns>True if the visibility changed.</returns>
    private bool UpdateVisibility(Beacon beacon, double rssiTolerance = RssiTolerance)
    {
        var wasVisible = VisibleBeacons.Contains(beacon);
        var isVisible = _selectedTypeFilter.Matches(beacon) &&
                        IsSignalStrongEnough(beacon, wasVisible ? rssiTolerance : 0) &&
                        (string.IsNullOrWhiteSpace(SearchText) || BeaconFormatter.Contains(beacon, SearchText.Trim()));
        if (isVisible == wasVisible) return false;

        if (isVisible)
        {
            var sequenceNumber = _trackedBeacons[beacon];
            var index = VisibleBeacons.Count;
            while (index > 0 && _trackedBeacons[VisibleBeacons[index - 1]] > sequenceNumber) index--;
            VisibleBeacons.Insert(index, beacon);
        }
        else
        {
            VisibleBeacons.Remove(beacon);
        }
        return true;
    }

    private bool IsSignalStrongEnough(Beacon beacon, double tolerance) =>
        !Settings.IsSignalFilterActive || beacon.Rssi >= Settings.MinimumRssi - tolerance;

    private void UpdateCounts()
    {
        foreach (var filter in TypeFilters) filter.Count = _trackedBeacons.Keys.Count(filter.Matches);
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(IsListEmpty));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyText));
    }

    private void OnWatcherStopped(BTError error)
    {
        if (error.BluetoothErrorCode == BTError.BluetoothError.Success) return;

        SetScanning(false);
        Status = error.BluetoothErrorCode switch
        {
            BTError.BluetoothError.RadioNotAvailable => "Bluetooth is turned off or not available.",
            BTError.BluetoothError.ConsentRequired or BTError.BluetoothError.DisabledByUser =>
                "Access to Bluetooth was denied. Please allow it in the system settings.",
            BTError.BluetoothError.DisabledByPolicy => "Bluetooth is disabled by policy.",
            BTError.BluetoothError.NotSupported => "Bluetooth LE scanning is not supported on this device.",
            BTError.BluetoothError.LocationServicesDisabled =>
                "Location is turned off. Android only finds Bluetooth beacons while location is turned on.",
            _ => $"Scanning stopped: {error.BluetoothErrorCode}"
        };
    }
}
