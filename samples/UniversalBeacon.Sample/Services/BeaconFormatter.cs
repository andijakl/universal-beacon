using System.Globalization;
using UniversalBeacon.Library.Core.Entities;
using UniversalBeacon.Library.Core.Interop;

namespace UniversalBeacon.Sample.Services;

/// <summary>
/// Readable texts for beacons and Bluetooth identifiers, used for the display and for searching.
/// </summary>
public static class BeaconFormatter
{
    /// <summary>
    /// A few well-known company identifiers, to make the raw advertisement data easier to read.
    /// See the Bluetooth SIG "Assigned Numbers" for the complete lists.
    /// </summary>
    private static readonly Dictionary<ushort, string> KnownCompanies = new()
    {
        [0x0006] = "Microsoft",
        [0x004C] = "Apple",
        [0x0059] = "Nordic Semiconductor",
        [0x0075] = "Samsung",
        [0x0087] = "Garmin",
        [0x009E] = "Bose",
        [0x00E0] = "Google",
        [0x012D] = "Sony",
        [0x0499] = "Ruuvi Innovations",
    };

    private static readonly Dictionary<uint, string> KnownServices = new()
    {
        [0x180A] = "Device Information",
        [0x180F] = "Battery",
        [0x1812] = "Human Interface Device",
        [0xFD6F] = "Exposure Notification",
        [0xFE2C] = "Google Fast Pair",
        [0xFEAA] = "Eddystone",
    };

    /// <summary>
    /// Company identifier with its name if known, e.g. "0x004C (Apple)".
    /// </summary>
    public static string Company(ushort companyId)
    {
        var text = "0x" + companyId.ToString("X4", CultureInfo.InvariantCulture);
        return KnownCompanies.TryGetValue(companyId, out var name) ? $"{text} ({name})" : text;
    }

    /// <summary>
    /// Service UUID in its short form with its name if known, e.g. "0xFE2C (Google Fast Pair)".
    /// </summary>
    public static string Service(Guid uuid)
    {
        var text = BluetoothUuids.ToShortString(uuid);
        return BluetoothUuids.TryGetShortUuid(uuid, out var shortUuid) &&
               KnownServices.TryGetValue(shortUuid, out var name)
            ? $"{text} ({name})"
            : text;
    }

    public static string BeaconType(Beacon.BeaconTypeEnum type) => type switch
    {
        Beacon.BeaconTypeEnum.iBeacon => "iBeacon",
        Beacon.BeaconTypeEnum.Eddystone => "Eddystone",
        _ => "Other device"
    };

    /// <summary>
    /// True if the name, address, type, service UUIDs or any frame value contains the text.
    /// </summary>
    public static bool Contains(Beacon beacon, string text)
    {
        bool IsMatch(string? value) => value?.Contains(text, StringComparison.OrdinalIgnoreCase) == true;

        return IsMatch(beacon.LocalName) ||
               IsMatch(beacon.BluetoothAddressAsString) ||
               IsMatch(BeaconType(beacon.BeaconType)) ||
               beacon.ServiceUuids.Any(uuid => IsMatch(Service(uuid))) ||
               beacon.BeaconFrames.Any(frame => IsMatch(frame switch
               {
                   ManufacturerDataFrame manufacturer => Company(manufacturer.CompanyId),
                   ServiceDataFrame service => Service(service.ServiceUuid),
                   FindHubNetworkFrame => "Find Hub Network accessory",
                   _ => null
               }) || BeaconExporter.FrameValues(frame).Values.Any(IsMatch));
    }
}
