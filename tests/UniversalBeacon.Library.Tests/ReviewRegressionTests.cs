using UniversalBeacon.Library.Core.Entities;
using UniversalBeacon.Library.Core.Interfaces;
using UniversalBeacon.Library.Core.Interop;
using static UniversalBeacon.Library.Tests.TestData;

namespace UniversalBeacon.Library.Tests;

/// <summary>
/// Regression tests for issues found in the code review of version 4.1.
/// </summary>
public class ReviewRegressionTests
{
    private const ulong Address = 0xC47F510A1234;

    private sealed class FakeProvider : IBluetoothPacketProvider
    {
        public event EventHandler<BLEAdvertisementPacketArgs>? AdvertisementPacketReceived;
#pragma warning disable CS0067 // Not needed by these tests
        public event EventHandler<BTError>? WatcherStopped;
#pragma warning restore CS0067

        public void Send(BLEAdvertisementPacket packet) =>
            AdvertisementPacketReceived?.Invoke(this, new BLEAdvertisementPacketArgs(packet));

        public void Start() { }
        public void Stop() { }
    }

    // --- Frame change notifications ---

    [Fact]
    public void Update_RaisesPayloadChangedAfterParsedPropertiesAreUpdated()
    {
        var frame = new UidEddystoneFrame(Hex(UidPayload));
        string? namespaceWhenPayloadChanged = null;
        frame.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(BeaconFrameBase.Payload)) namespaceWhenPayloadChanged = frame.NamespaceIdAsString;
        };

        frame.Update(new UidEddystoneFrame(Hex("AA FE 00 EE 11111111111111111111 0BDB87539B67 0000")));

        Assert.Equal("11111111111111111111", namespaceWhenPayloadChanged);
    }

    [Fact]
    public void Setter_RaisesPayloadChanged()
    {
        var frame = new UidEddystoneFrame(-18, Hex("EDD1EBEAC04E5DEFA017"), Hex("0BDB87539B67"));
        var changed = new List<string?>();
        frame.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        frame.RangingData = -20;

        Assert.Contains(nameof(BeaconFrameBase.Payload), changed);
        Assert.Equal(unchecked((byte)-20), frame.Payload![3]);
    }

    [Fact]
    public void ByteArrayGetters_ReturnCopies()
    {
        var uid = new UidEddystoneFrame(Hex(UidPayload));
        var eid = new EidEddystoneFrame(Hex(EidPayload));
        var findHub = new FindHubNetworkFrame(Concat(Hex("AA FE 40"), Repeat(0x11, 20)));
        var etlm = new EncryptedTlmEddystoneFrame(Hex(EncryptedTlmPayload));

        uid.Payload![4] = 0;
        uid.NamespaceId![0] = 0;
        uid.InstanceId![0] = 0;
        eid.EphemeralIdentifier![0] = 0;
        findHub.EphemeralIdentifier![0] = 0;
        etlm.EncryptedData![0] = 0;

        Assert.Equal(Hex(UidPayload), uid.Payload);
        Assert.Equal("EDD1EBEAC04E5DEFA017", uid.NamespaceIdAsString);
        Assert.Equal("0BDB87539B67", uid.InstanceIdAsString);
        Assert.Equal("1122334455667788", eid.EphemeralIdentifierAsString);
        Assert.Equal(0x11, findHub.EphemeralIdentifier![0]);
        Assert.Equal("0102030405060708090A0B0C", etlm.EncryptedDataAsString);
    }

    // --- Frame encoding validation ---

    [Theory]
    [InlineData("https://a\u0007b")]          // control character would decode as expansion code
    [InlineData("https://ä.com")]             // non-ASCII
    [InlineData("https://a b.com")]           // space is reserved
    [InlineData("https://abcdefghijklmnopqr")] // 18 bytes after the scheme
    public void Url_UnencodableUrl_HasNoPayload(string url)
    {
        Assert.Null(new UrlEddystoneFrame(0, url).Payload);
    }

    [Fact]
    public void Url_MaximumLength_IsEncoded()
    {
        var frame = new UrlEddystoneFrame(0, "https://abcdefghijklmnopq"); // 17 bytes after the scheme

        Assert.NotNull(frame.Payload);
        Assert.Equal("https://abcdefghijklmnopq", new UrlEddystoneFrame(frame.Payload!).CompleteUrl);
    }

    [Fact]
    public void Uid_WrongLengthIds_AreStoredAsNull()
    {
        var frame = new UidEddystoneFrame(-18, Hex("EDD1EBEAC04E5DEFA017"), Hex("0BDB87539B67"));

        frame.InstanceId = Hex("010203040506070809");

        Assert.Null(frame.InstanceId);
        Assert.Null(frame.Payload);
        Assert.Equal(0UL, frame.InstanceIdAsNumber);
    }

    [Fact]
    public void Tlm_NaNTemperature_IsEncodedAsNotSupported()
    {
        var frame = new TlmEddystoneFrame(0, 3000, float.NaN, 0, 0);

        Assert.Equal(Hex("8000"), frame.Payload![6..8]);
    }

    // --- Eddystone detection ---

    [Fact]
    public void UuidListDataSection_IsNotParsedAsEddystoneFrame()
    {
        // Windows used to report all AD structures as data sections, e.g. a UUID list FEAA, FE2C.
        var packet = new BLEAdvertisementPacket
        {
            BluetoothAddress = Address,
            Advertisement = new BLEAdvertisement
            {
                DataSections = [new BLEAdvertisementDataSection { DataType = 0x03, Data = Hex("AAFE2CFE") }]
            }
        };

        var beacon = new Beacon(packet);

        Assert.Equal(Beacon.BeaconTypeEnum.Unknown, beacon.BeaconType);
        Assert.Empty(beacon.BeaconFrames);
    }

    [Fact]
    public void ServiceData32_StartingWithEddystoneBytes_IsNotEddystone()
    {
        // 32-bit service UUID 0x1234FEAA, transmitted as AA FE 34 12
        var beacon = new Beacon(Packet(Address, AdStructure(0x20, Hex("AAFE3412 0102"))));

        Assert.Equal(Beacon.BeaconTypeEnum.Unknown, beacon.BeaconType);
        var frame = Assert.IsType<ServiceDataFrame>(Assert.Single(beacon.BeaconFrames));
        Assert.Equal("0x1234FEAA", frame.ServiceUuidAsString);
        Assert.Equal("0102", frame.DataAsString);
    }

    // --- Limits for raw data ---

    [Fact]
    public void RawData_IsLimitedPerDevice()
    {
        var beacon = new Beacon(Packet(Address, []));

        for (var i = 0; i < 40; i++)
        {
            var uuid16 = BitConverter.GetBytes((ushort)(0x1000 + i)); // little-endian
            beacon.UpdateBeacon(Packet(Address, Concat(
                AdStructure(0x03, uuid16),
                AdStructure(0x16, Concat(uuid16, [0x01])))));
        }

        Assert.Equal(32, beacon.ServiceUuids.Count);
        Assert.Equal(32, beacon.BeaconFrames.Count);
    }

    // --- Parser coverage ---

    [Fact]
    public void Parse_32BitUuidList()
    {
        var advertisement = BLEAdvertisement.Parse(AdStructure(0x05, Hex("78563412")));

        Assert.Equal(BluetoothUuids.FromShortUuid(0x12345678), Assert.Single(advertisement.ServiceUuids));
    }

    // --- BeaconManager ---

    [Fact]
    public void BeaconManager_RemoveAndAddByApp_DoesNotUpdateOrphanedBeacon()
    {
        var provider = new FakeProvider();
        using var manager = new BeaconManager(provider);
        provider.Send(Packet(1, []));
        var orphan = manager.BluetoothBeacons[0];

        // The app replaces the beacon - the number of beacons stays the same.
        manager.BluetoothBeacons.RemoveAt(0);
        manager.BluetoothBeacons.Add(new Beacon(Beacon.BeaconTypeEnum.Unknown) { BluetoothAddress = 2 });
        provider.Send(Packet(1, [], rssi: -10));

        Assert.Equal(2, manager.BluetoothBeacons.Count);
        Assert.Contains(manager.BluetoothBeacons, b => b.BluetoothAddress == 1 && b.Rssi == -10);
        Assert.NotEqual(-10, orphan.Rssi);
    }

    [Fact]
    public void BeaconManager_AppHandlerMayModifyCollectionDuringChange()
    {
        var provider = new FakeProvider();
        using var manager = new BeaconManager(provider);
        // A single app handler may modify an ObservableCollection while handling its change event.
        manager.BluetoothBeacons.CollectionChanged += (_, _) =>
        {
            if (manager.BluetoothBeacons.Count > 1) manager.BluetoothBeacons.RemoveAt(0);
        };

        provider.Send(Packet(1, []));
        provider.Send(Packet(2, []));
        provider.Send(Packet(1, [], rssi: -10));

        // Beacon 1 was removed by the handler, so the manager must add it again instead of
        // updating the removed instance.
        Assert.Single(manager.BluetoothBeacons);
        Assert.Equal(1UL, manager.BluetoothBeacons[0].BluetoothAddress);
        Assert.Equal(-10, manager.BluetoothBeacons[0].Rssi);
    }

    [Fact]
    public void WindowsStyleDataSections_OnlyServiceDataIsParsed()
    {
        // Windows reports all AD structures as data sections, including flags and the UUID list.
        var packet = new BLEAdvertisementPacket
        {
            BluetoothAddress = Address,
            Advertisement = new BLEAdvertisement
            {
                ServiceUuids = [EddystoneServiceUuid],
                DataSections =
                [
                    new BLEAdvertisementDataSection { DataType = 0x01, Data = [0x06] },
                    new BLEAdvertisementDataSection { DataType = 0x03, Data = Hex("AAFE") },
                    new BLEAdvertisementDataSection { DataType = 0x16, Data = Hex(UidPayload) }
                ]
            }
        };

        var beacon = new Beacon(packet);

        Assert.IsType<UidEddystoneFrame>(Assert.Single(beacon.BeaconFrames));
    }

    [Fact]
    public void BeaconManager_ReplacedCollection_IsUsed()
    {
        var provider = new FakeProvider();
        using var manager = new BeaconManager(provider);
        provider.Send(Packet(1, []));

        manager.BluetoothBeacons = [];
        provider.Send(Packet(1, []));

        Assert.Single(manager.BluetoothBeacons);
    }

    [Fact]
    public void BeaconManager_AddressChangedByApp_DoesNotThrow()
    {
        var provider = new FakeProvider();
        using var manager = new BeaconManager(provider);
        provider.Send(Packet(1, []));

        manager.BluetoothBeacons[0].BluetoothAddress = 5;
        provider.Send(Packet(1, []));

        Assert.Equal(2, manager.BluetoothBeacons.Count);
    }

    [Fact]
    public void BeaconManager_Clear_AllowsBeaconsToBeAddedAgain()
    {
        var provider = new FakeProvider();
        using var manager = new BeaconManager(provider);
        var added = 0;
        manager.BeaconAdded += (_, _) => added++;
        provider.Send(Packet(1, []));

        manager.Clear();
        provider.Send(Packet(1, []));

        Assert.Single(manager.BluetoothBeacons);
        Assert.Equal(2, added);
    }

    [Fact]
    public void BeaconManager_Dispose_DropsQueuedAdvertisements()
    {
        var provider = new FakeProvider();
        var queued = new List<Action>();
        var manager = new BeaconManager(provider, queued.Add);
        provider.Send(Packet(1, []));

        manager.Dispose();
        Assert.Single(queued).Invoke();

        Assert.Empty(manager.BluetoothBeacons);
    }
}
