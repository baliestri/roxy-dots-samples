// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace DeviceFleet.Fleet;

/// <summary>The whole fleet in a few numbers.</summary>
/// <param name="Devices">The known devices.</param>
/// <param name="Online">Those that are not offline.</param>
/// <param name="Temperature">The last temperatures of the online devices, or null when there are none.</param>
/// <param name="Alerts">The devices with each alert.</param>
/// <param name="Readings">The readings since the fleet was opened.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct FleetSummary(
  int Devices,
  int Online,
  TemperatureSummary? Temperature,
  AlertCounts Alerts,
  ReadingCounts Readings);
