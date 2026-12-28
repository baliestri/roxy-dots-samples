// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace DeviceFleet.Fleet;

/// <summary>What a fleet accepts.</summary>
/// <param name="MaximumDevices">The most devices. Readings of any other are ignored.</param>
/// <param name="OfflineAfter">The silence that makes a device offline, in milliseconds.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct FleetLimits(int MaximumDevices, long OfflineAfter);
