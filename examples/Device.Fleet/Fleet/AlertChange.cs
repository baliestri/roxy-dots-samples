// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace DeviceFleet.Fleet;

/// <summary>The alerts of a device after they changed.</summary>
/// <param name="Device">The number of the device.</param>
/// <param name="Alerts">Every alert that is active now.</param>
/// <param name="At">When they changed, in Unix milliseconds.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct AlertChange(uint Device, Alerts Alerts, long At);
