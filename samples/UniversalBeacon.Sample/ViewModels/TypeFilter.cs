using CommunityToolkit.Mvvm.ComponentModel;
using UniversalBeacon.Library.Core.Entities;

namespace UniversalBeacon.Sample.ViewModels;

/// <summary>
/// A device type that the list can be filtered by, with the number of matching devices.
/// </summary>
public partial class TypeFilter(string name, Func<Beacon.BeaconTypeEnum, bool> matches) : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Text))]
    public partial int Count { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Description))]
    public partial bool IsSelected { get; set; }

    public string Text => $"{name}  {Count}";

    /// <summary>
    /// For screen readers, as the selection is otherwise only visible through the color.
    /// </summary>
    public string Description => IsSelected ? $"Filter: {name}, selected" : $"Filter: {name}";

    public bool Matches(Beacon beacon) => matches(beacon.BeaconType);
}
