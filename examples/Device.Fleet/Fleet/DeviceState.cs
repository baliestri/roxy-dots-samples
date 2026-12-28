// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace DeviceFleet.Fleet;

/// <summary>Everything the fleet knows about a device.</summary>
/// <param name="Reading">The last reading.</param>
/// <param name="ReceivedAt">When it arrived, in Unix milliseconds.</param>
/// <param name="Alerts">The active alerts.</param>
/// <param name="AlertsAt">When the alerts last changed, in Unix milliseconds, or zero if they never did.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct DeviceState(DeviceReading Reading, long ReceivedAt, Alerts Alerts, long AlertsAt);
