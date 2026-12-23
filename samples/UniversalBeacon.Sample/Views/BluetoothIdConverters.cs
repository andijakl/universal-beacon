using System.Globalization;
using UniversalBeacon.Library.Core.Entities;
using UniversalBeacon.Sample.Services;

namespace UniversalBeacon.Sample.Views;

/// <summary>
/// Base class for converters that are only used to display values.
/// </summary>
public abstract class DisplayConverter : IValueConverter
{
    public abstract object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// Formats a company identifier, e.g. "0x004C (Apple)".
/// </summary>
public class CompanyIdToTextConverter : DisplayConverter
{
    public override object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ushort companyId ? BeaconFormatter.Company(companyId) : string.Empty;
}

/// <summary>
/// Formats a service UUID in its short form, e.g. "0xFE2C (Google Fast Pair)".
/// </summary>
public class ServiceUuidToTextConverter : DisplayConverter
{
    public override object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Guid uuid ? BeaconFormatter.Service(uuid) : string.Empty;
}

/// <summary>
/// Display name of the beacon type, e.g. "Other device".
/// </summary>
public class BeaconTypeToTextConverter : DisplayConverter
{
    public override object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Beacon.BeaconTypeEnum type ? BeaconFormatter.BeaconType(type) : string.Empty;
}

/// <summary>
/// Accent color of the beacon type.
/// </summary>
public class BeaconTypeToColorConverter : DisplayConverter
{
    private static readonly Color IBeaconColor = Color.FromArgb("#0067C0");
    private static readonly Color EddystoneColor = Color.FromArgb("#1B7F3B");
    private static readonly Color OtherColor = Color.FromArgb("#6B7280");

    public override object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        Beacon.BeaconTypeEnum.iBeacon => IBeaconColor,
        Beacon.BeaconTypeEnum.Eddystone => EddystoneColor,
        _ => OtherColor
    };
}

/// <summary>
/// Opacity of a bar of the signal strength indicator. The parameter is the signal strength in dBm
/// from which on the bar is filled.
/// </summary>
public class RssiToOpacityConverter : DisplayConverter
{
    public override object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is short rssi &&
        int.TryParse(parameter as string, NumberStyles.Integer, CultureInfo.InvariantCulture, out var threshold) &&
        rssi >= threshold
            ? 1.0
            : 0.2;
}

/// <summary>
/// True if the value is a non-empty string, e.g. to hide labels without content.
/// </summary>
public class IsNotEmptyConverter : DisplayConverter
{
    public override object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string text && text.Length > 0;
}
