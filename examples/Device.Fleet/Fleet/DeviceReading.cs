// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using System.Text.Json.Serialization;

namespace DeviceFleet.Fleet;

/// <summary>What a device reports. In JSON, a missing value is an error, and not zero.</summary>
/// <param name="Device">The number of the device, from 1.</param>
/// <param name="Temperature">In degrees Celsius.</param>
/// <param name="Battery">In percent.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct DeviceReading(
  [property: JsonRequired] uint Device,
  [property: JsonRequired] float Temperature,
  [property: JsonRequired] float Battery);
