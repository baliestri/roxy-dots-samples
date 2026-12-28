// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace DeviceFleet.Fleet;

/// <summary>The time that the systems see. It is saved with the devices.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct FleetClock {
  public long Now;

  /// <summary>Goes up each time the alert changes are taken. It starts at one, and a new device has zero.</summary>
  public long Tick;
}
