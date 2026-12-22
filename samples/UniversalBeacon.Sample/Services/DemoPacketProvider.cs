using System.Text;
using UniversalBeacon.Library.Core.Interfaces;
using UniversalBeacon.Library.Core.Interop;

namespace UniversalBeacon.Sample.Services;

/// <summary>
/// Simulates advertisements of a few made-up devices instead of scanning for real ones - to try the app
/// without Bluetooth hardware, and for screenshots that don't contain addresses of real devices.
/// Enabled by setting the environment variable UNIVERSAL_BEACON_DEMO to 1.
/// </summary>
public sealed class DemoPacketProvider : IBluetoothPacketProvider, IDisposable
{
    private sealed record DemoDevice(ulong Address, short Rssi, params byte[][] Advertisements);

    // Bluetooth advertising data types
    private const byte ServiceUuids16 = 0x03;
    private const byte LocalName = 0x09;
    private const byte ServiceData16 = 0x16;
    private const byte ManufacturerData = 0xFF;

    private static readonly DemoDevice[] Devices =
    [
        // iBeacon with the UUID of Apple's AirLocate example
        new(0x020000000001, -52,
            Structure(ManufacturerData, "4C000215" + "E2C56DB5DFFB48D2B060D0F5A71096E0" + "0001" + "002A" + "C5")),
        // Eddystone beacon that alternates between UID, URL (https://github.com/) and telemetry
        new(0x020000000002, -63,
            Eddystone("00EE" + "00112233445566778899" + "AABBCCDDEEFF" + "0000"),
            Eddystone("10EE03" + Convert.ToHexString(Encoding.ASCII.GetBytes("github")) + "00"),
            Eddystone("2000" + "0BB8" + "1680" + "0001E240" + "000F4240")),
        new(0x020000000003, -71,
            [.. Name("Demo headphones"), .. Structure(ServiceUuids16, "2CFE"), .. Structure(ServiceData16, "2CFE" + "00A1B2C3")]),
        new(0x020000000004, -78,
            [.. Structure(ServiceUuids16, "6446"), .. Structure(ManufacturerData, "9999" + "A1B2")]),
        new(0x020000000005, -86,
            [.. Name("Demo sensor"), .. Structure(ServiceUuids16, "0A180F18")]),
        new(0x020000000006, -92,
            Structure(ManufacturerData, "0600" + "0109200212345678"))
    ];

    private readonly object _lock = new();
    private Timer? _timer;
    private int _round;

    public event EventHandler<BLEAdvertisementPacketArgs>? AdvertisementPacketReceived;

    /// <summary>
    /// Never raised, as the simulation can't fail.
    /// </summary>
    public event EventHandler<BTError>? WatcherStopped
    {
        add { }
        remove { }
    }

    public static bool IsEnabled => Environment.GetEnvironmentVariable("UNIVERSAL_BEACON_DEMO") == "1";

    public void Start()
    {
        lock (_lock)
        {
            _timer ??= new Timer(_ => SendAdvertisements(), null, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            _timer?.Dispose();
            _timer = null;
        }
    }

    public void Dispose() => Stop();

    private void SendAdvertisements()
    {
        var round = Interlocked.Increment(ref _round);
        foreach (var device in Devices)
        {
            AdvertisementPacketReceived?.Invoke(this, new BLEAdvertisementPacketArgs(new BLEAdvertisementPacket
            {
                BluetoothAddress = device.Address,
                RawSignalStrengthInDBm = (short)(device.Rssi + Random.Shared.Next(-2, 3)),
                Timestamp = DateTimeOffset.Now,
                Advertisement = BLEAdvertisement.Parse(device.Advertisements[round % device.Advertisements.Length])
            }));
        }
    }

    private static byte[] Eddystone(string frame) =>
        [.. Structure(ServiceUuids16, "AAFE"), .. Structure(ServiceData16, "AAFE" + frame)];

    private static byte[] Name(string name) => Structure(LocalName, Convert.ToHexString(Encoding.UTF8.GetBytes(name)));

    /// <summary>
    /// Advertising data structure: length, type, data.
    /// </summary>
    private static byte[] Structure(byte type, string hexData)
    {
        var data = Convert.FromHexString(hexData);
        return [(byte)(data.Length + 1), type, .. data];
    }
}
