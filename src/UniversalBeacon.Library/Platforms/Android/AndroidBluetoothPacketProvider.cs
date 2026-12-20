// Copyright 2015 - 2026 Andreas Jakl, Chris Tacke. All rights reserved.
// https://github.com/andijakl/universal-beacon
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//    http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System;
using System.Collections.Generic;
using Android.Bluetooth;
using Android.Bluetooth.LE;
using Android.Content;
using UniversalBeacon.Library.Core.Interfaces;
using UniversalBeacon.Library.Core.Interop;

namespace UniversalBeacon.Library;

/// <summary>
/// Bluetooth LE advertisement provider for Android, based on the BluetoothLeScanner.
///
/// Your app needs to declare and request the permissions to scan for Bluetooth devices:
/// on Android 12+ BLUETOOTH_SCAN (without the neverForLocation flag, which would filter beacons)
/// plus ACCESS_FINE_LOCATION; on older versions BLUETOOTH and BLUETOOTH_ADMIN (both with
/// maxSdkVersion 30) plus ACCESS_FINE_LOCATION.
///
/// Android limitations to be aware of: scans are throttled silently if an app starts more than
/// 5 scans within 30 seconds; scans without filters are paused while the screen is off;
/// on Android 6 - 11, no results are delivered while the location setting is turned off.
/// </summary>
public sealed class AndroidBluetoothPacketProvider : IBluetoothPacketProvider, IDisposable
{
    public event EventHandler<BLEAdvertisementPacketArgs>? AdvertisementPacketReceived;
    public event EventHandler<BTError>? WatcherStopped;

    private readonly Context _context;
    private readonly BluetoothAdapter? _adapter;
    private readonly BLEScanCallback _scanCallback;
    private readonly BluetoothStateReceiver _stateReceiver;
    private readonly object _lock = new();
    private BluetoothLeScanner? _scanner;
    private bool _stateReceiverRegistered;
    private bool _disposed;

    /// <summary>
    /// Scan mode used when starting the scan. Defaults to low latency, which
    /// is best suited for apps in the foreground.
    /// </summary>
    public Android.Bluetooth.LE.ScanMode ScanMode { get; set; } = Android.Bluetooth.LE.ScanMode.LowLatency;

    /// <summary>
    /// True while the scan is running.
    /// </summary>
    public bool IsScanning => _scanner != null;

    /// <param name="context">Android context, e.g., the application context.</param>
    public AndroidBluetoothPacketProvider(Context context)
    {
        // Keep the application context to register for Bluetooth state changes without leaking an activity.
        _context = context.ApplicationContext ?? context;
        var manager = _context.GetSystemService(Context.BluetoothService) as BluetoothManager;
        _adapter = manager?.Adapter;
        _scanCallback = new BLEScanCallback();
        _scanCallback.AdvertisementPacketReceived += ScanCallback_AdvertisementPacketReceived;
        _scanCallback.ScanFailed += ScanCallback_ScanFailed;
        _stateReceiver = new BluetoothStateReceiver(OnBluetoothTurnedOff);
    }

    private void ScanCallback_AdvertisementPacketReceived(object? sender, BLEAdvertisementPacketArgs e)
    {
        // Android can still deliver results that were queued before the scan was stopped.
        if (_scanner == null) return;
        AdvertisementPacketReceived?.Invoke(this, e);
    }

    private void ScanCallback_ScanFailed(object? sender, ScanFailure e)
    {
        lock (_lock)
        {
            if (_scanner == null) return;
            // Android keeps the callback registered after some scan errors - unregister it,
            // otherwise every later start fails with "already started".
            StopScanSafely(_scanner);
            _scanner = null;
            UnregisterStateReceiver();
        }
        var error = e == ScanFailure.FeatureUnsupported
            ? BTError.BluetoothError.NotSupported
            : BTError.BluetoothError.OtherError;
        WatcherStopped?.Invoke(this, new BTError(error));
    }

    private void OnBluetoothTurnedOff()
    {
        // Android stops the scan without calling OnScanFailed when Bluetooth is turned off.
        lock (_lock)
        {
            if (_scanner == null) return;
            _scanner = null;
            UnregisterStateReceiver();
        }
        WatcherStopped?.Invoke(this, new BTError(BTError.BluetoothError.RadioNotAvailable));
    }

    /// <summary>
    /// Start scanning for Bluetooth LE advertisements.
    /// If Bluetooth is not available or turned off, or if the app is missing the required permission,
    /// the WatcherStopped event is raised with the according error code.
    /// If Bluetooth is turned off while scanning, WatcherStopped is raised with RadioNotAvailable.
    /// </summary>
    public void Start()
    {
        BTError.BluetoothError? error = null;
        lock (_lock)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(AndroidBluetoothPacketProvider));
            if (_scanner != null) return;

            try
            {
                var scanner = _adapter is { IsEnabled: true } ? _adapter.BluetoothLeScanner : null;
                if (scanner == null)
                {
                    error = BTError.BluetoothError.RadioNotAvailable;
                }
                else
                {
                    var settings = new ScanSettings.Builder()
                        .SetScanMode(ScanMode)!
                        .Build();
                    scanner.StartScan(new List<ScanFilter>(), settings, _scanCallback);
                    _scanner = scanner;
                    RegisterStateReceiver();
                }
            }
            catch (Java.Lang.SecurityException)
            {
                error = BTError.BluetoothError.ConsentRequired;
            }
            catch (Java.Lang.IllegalStateException)
            {
                // Bluetooth was turned off while starting.
                error = BTError.BluetoothError.RadioNotAvailable;
            }
        }

        if (error != null)
        {
            WatcherStopped?.Invoke(this, new BTError(error.Value));
        }
    }

    /// <summary>
    /// Stop scanning for Bluetooth LE advertisements.
    /// </summary>
    public void Stop()
    {
        lock (_lock)
        {
            if (_scanner == null) return;
            StopScanSafely(_scanner);
            _scanner = null;
            UnregisterStateReceiver();
        }
        WatcherStopped?.Invoke(this, new BTError(BTError.BluetoothError.Success));
    }

    private void StopScanSafely(BluetoothLeScanner scanner)
    {
        try
        {
            scanner.StopScan(_scanCallback);
        }
        catch (Java.Lang.IllegalStateException)
        {
            // Bluetooth was turned off in the meantime - the scan is stopped anyway.
        }
        catch (Java.Lang.SecurityException)
        {
            // Permission was revoked in the meantime.
        }
    }

    private void RegisterStateReceiver()
    {
        if (_stateReceiverRegistered) return;
        // ACTION_STATE_CHANGED is a protected system broadcast - no export flag is required.
        _context.RegisterReceiver(_stateReceiver, new IntentFilter(BluetoothAdapter.ActionStateChanged));
        _stateReceiverRegistered = true;
    }

    private void UnregisterStateReceiver()
    {
        if (!_stateReceiverRegistered) return;
        try
        {
            _context.UnregisterReceiver(_stateReceiver);
        }
        catch (Java.Lang.IllegalArgumentException)
        {
            // Not registered.
        }
        _stateReceiverRegistered = false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        Stop();
        _disposed = true;
        // The callback object is intentionally not disposed: Android may still deliver queued results
        // to it, which would fail for a disposed managed peer. Unsubscribing is sufficient.
        _scanCallback.AdvertisementPacketReceived -= ScanCallback_AdvertisementPacketReceived;
        _scanCallback.ScanFailed -= ScanCallback_ScanFailed;
    }

    /// <summary>
    /// Notifies when Bluetooth is turned off.
    /// </summary>
    private sealed class BluetoothStateReceiver : BroadcastReceiver
    {
        private readonly Action? _onTurnedOff;

        public BluetoothStateReceiver(Action onTurnedOff)
        {
            _onTurnedOff = onTurnedOff;
        }

        // Required by .NET for Android to re-create the managed peer if needed.
        private BluetoothStateReceiver(IntPtr handle, Android.Runtime.JniHandleOwnership transfer)
            : base(handle, transfer)
        {
        }

        public override void OnReceive(Context? context, Intent? intent)
        {
            if (intent?.Action != BluetoothAdapter.ActionStateChanged) return;
            var state = (State)intent.GetIntExtra(BluetoothAdapter.ExtraState, (int)State.Off);
            if (state is State.TurningOff or State.Off)
            {
                _onTurnedOff?.Invoke();
            }
        }
    }
}
