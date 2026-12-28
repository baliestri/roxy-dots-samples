// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace DeviceFleet.Fleet;

/// <summary>Temperatures in degrees Celsius.</summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct TemperatureSummary(double Mean, float Lowest, float Highest);
