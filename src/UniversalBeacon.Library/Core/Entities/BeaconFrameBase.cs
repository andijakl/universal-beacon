// Copyright 2015 - 2026 Andreas Jakl. All rights reserved.
// https://github.com/andijakl/universal-beacon
//
// Based on the Eddystone specification by Google,
// available under Apache License, Version 2.0 from
// https://github.com/google/eddystone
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

using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace UniversalBeacon.Library.Core.Entities;

/// <summary>
/// Abstract class for every Bluetooth Beacon frame.
/// Common is that every frame has a payload / data, which derived classes can
/// further parse and make it more accessible through custom properties depending
/// on the beacon specification.
/// </summary>
public abstract class BeaconFrameBase : INotifyPropertyChanged
{
    // Kept as protected field for compatibility with derived classes outside of this library.
#pragma warning disable IDE1006 // Naming Styles
    protected byte[]? _payload;
#pragma warning restore IDE1006

    /// <summary>
    /// The raw byte payload of this beacon frame.
    /// Derived classes can add additional functionality to parse or update the payload.
    ///
    /// Note: directly setting the payload does not lead to the class re-parsing the payload
    /// into its instance variables (if applicable in the derived class).
    /// Call ParsePayload() manually from the derived class if you wish to enable this behavior.
    /// The getter returns a copy - modifying it doesn't change the frame.
    /// </summary>
    public byte[]? Payload
    {
        get => ByteHelpers.CopyOrNull(_payload);
        set
        {
            if (ByteHelpers.BytesEqual(_payload, value)) return;
            _payload = ByteHelpers.CopyOrNull(value);
            OnPropertyChanged();
        }
    }

    protected BeaconFrameBase()
    {
    }

    protected BeaconFrameBase(byte[]? payload)
    {
        _payload = ByteHelpers.CopyOrNull(payload);
    }

    protected BeaconFrameBase(BeaconFrameBase other) : this(other._payload)
    {
    }

    /// <summary>
    /// Update payload based on supplied other frame - usually a newly received frame of the same type.
    /// Derived classes re-parse the new payload in <see cref="OnPayloadUpdated"/>, so that all
    /// properties are up to date when PropertyChanged is raised for <see cref="Payload"/>.
    /// If the new payload is not valid for the frame type, the parsed properties keep their values.
    /// </summary>
    /// <param name="otherFrame">Frame to copy the payload from.</param>
    public virtual void Update(BeaconFrameBase otherFrame)
    {
        if (ByteHelpers.BytesEqual(_payload, otherFrame._payload)) return;
        _payload = ByteHelpers.CopyOrNull(otherFrame._payload);
        OnPayloadUpdated();
        OnPropertyChanged(nameof(Payload));
    }

    /// <summary>
    /// Called by <see cref="Update"/> after the payload was replaced, before PropertyChanged is raised
    /// for <see cref="Payload"/>. Derived classes parse the new payload here.
    /// </summary>
    protected virtual void OnPayloadUpdated()
    {
    }

    /// <summary>
    /// Checks if the payload is valid.
    /// Base implementation only checks if payload is not null.
    /// </summary>
    /// <returns>True if the payload is valid for this frame type.</returns>
    public virtual bool IsValid()
    {
        return _payload != null;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
