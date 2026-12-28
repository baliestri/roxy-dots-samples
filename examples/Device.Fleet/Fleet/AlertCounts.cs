// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace DeviceFleet.Fleet;

/// <summary>How many devices have each alert. A device can have several.</summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct AlertCounts(int HighTemperature, int LowBattery, int Offline);
