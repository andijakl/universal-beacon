using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using UniversalBeacon.Library.Core.Entities;
using UniversalBeacon.Library.Core.Interop;

namespace UniversalBeacon.Sample.Services;

/// <summary>
/// Exports the captured beacon data as JSON file and shares it through the platform's share dialog.
/// </summary>
public static class BeaconExporter
{
    /// <summary>
    /// Create the JSON document for the supplied beacons.
    /// </summary>
    public static string ToJson(IEnumerable<Beacon> beacons, DateTimeOffset exportedAt)
    {
        var document = new BeaconExportDocument(
            exportedAt,
            beacons.Select(ToExport).ToList());
        return JsonSerializer.Serialize(document, BeaconExportJsonContext.Default.BeaconExportDocument);
    }

    /// <summary>
    /// Write the beacons to a JSON file in the app's cache directory and open the share dialog.
    /// </summary>
    public static async Task ShareAsync(IEnumerable<Beacon> beacons)
    {
        var now = DateTimeOffset.Now;
        var path = Path.Combine(FileSystem.CacheDirectory,
            $"beacons-{now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}.json");
        await File.WriteAllTextAsync(path, ToJson(beacons, now));
        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Export Bluetooth beacons",
            File = new ShareFile(path, "application/json")
        });
    }

    private static BeaconExport ToExport(Beacon beacon) => new(
        beacon.BluetoothAddressAsString,
        beacon.BeaconType.ToString(),
        beacon.LocalName,
        beacon.Rssi,
        beacon.Timestamp,
        beacon.ServiceUuids.Select(BluetoothUuids.ToShortString).ToList(),
        beacon.BeaconFrames.Select(ToExport).ToList());

    private static FrameExport ToExport(BeaconFrameBase frame)
    {
        var payload = frame.Payload;
        return new FrameExport(
            FrameTypeName(frame),
            FrameValues(frame),
            payload == null ? null : Convert.ToHexString(payload));
    }

    private static string FrameTypeName(BeaconFrameBase frame) => frame switch
    {
        UidEddystoneFrame => "EddystoneUid",
        UrlEddystoneFrame => "EddystoneUrl",
        TlmEddystoneFrame => "EddystoneTlm",
        EncryptedTlmEddystoneFrame => "EddystoneEncryptedTlm",
        EidEddystoneFrame => "EddystoneEid",
        FindHubNetworkFrame => "FindHubNetwork",
        ProximityBeaconFrame => "IBeacon",
        ManufacturerDataFrame => "ManufacturerData",
        ServiceDataFrame => "ServiceData",
        _ => "Unknown"
    };

    /// <summary>
    /// The parsed values of the frame, formatted with the invariant culture.
    /// </summary>
    private static Dictionary<string, string> FrameValues(BeaconFrameBase frame)
    {
        static string Format(IFormattable value) => value.ToString(null, CultureInfo.InvariantCulture);

        return frame switch
        {
            UidEddystoneFrame uid => new()
            {
                ["namespace"] = uid.NamespaceIdAsString,
                ["instance"] = uid.InstanceIdAsString,
                ["rangingData"] = Format(uid.RangingData)
            },
            UrlEddystoneFrame url => new()
            {
                ["url"] = url.CompleteUrl ?? string.Empty,
                ["rangingData"] = Format(url.RangingData)
            },
            TlmEddystoneFrame tlm => new()
            {
                ["version"] = Format(tlm.Version),
                ["batteryInMilliV"] = Format(tlm.BatteryInMilliV),
                ["temperatureInC"] = Format(tlm.TemperatureInC),
                ["advertisementFrameCount"] = Format(tlm.AdvertisementFrameCount),
                ["timeSincePowerUp"] = tlm.TimeSincePowerUpAsTimeSpan.ToString("c", CultureInfo.InvariantCulture)
            },
            EncryptedTlmEddystoneFrame etlm => new()
            {
                ["encryptedData"] = etlm.EncryptedDataAsString,
                ["salt"] = etlm.Salt.ToString("X4", CultureInfo.InvariantCulture),
                ["messageIntegrityCheck"] = etlm.MessageIntegrityCheck.ToString("X4", CultureInfo.InvariantCulture)
            },
            EidEddystoneFrame eid => new()
            {
                ["ephemeralIdentifier"] = eid.EphemeralIdentifierAsString,
                ["rangingData"] = Format(eid.RangingData)
            },
            FindHubNetworkFrame findHub => new()
            {
                ["ephemeralIdentifier"] = findHub.EphemeralIdentifierAsString,
                ["unwantedTrackingProtection"] = findHub.IsUnwantedTrackingProtectionModeActive ? "true" : "false"
            },
            ProximityBeaconFrame proximity => new()
            {
                ["uuid"] = proximity.UuidAsString,
                ["major"] = Format(proximity.Major),
                ["minor"] = Format(proximity.Minor),
                ["txPower"] = Format(proximity.TxPower)
            },
            ManufacturerDataFrame manufacturer => new()
            {
                ["companyId"] = manufacturer.CompanyIdAsString,
                ["data"] = manufacturer.DataAsString
            },
            ServiceDataFrame service => new()
            {
                ["serviceUuid"] = service.ServiceUuidAsString,
                ["data"] = service.DataAsString
            },
            _ => []
        };
    }
}

public sealed record BeaconExportDocument(
    DateTimeOffset ExportedAt,
    List<BeaconExport> Beacons);

public sealed record BeaconExport(
    string Address,
    string Type,
    string? LocalName,
    short Rssi,
    DateTimeOffset LastSeen,
    List<string> ServiceUuids,
    List<FrameExport> Frames);

public sealed record FrameExport(
    string Type,
    Dictionary<string, string> Values,
    string? RawPayload);

/// <summary>
/// Source-generated serializer, so that the export also works in trimmed (iOS, Mac Catalyst) builds.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(BeaconExportDocument))]
internal partial class BeaconExportJsonContext : JsonSerializerContext
{
}
