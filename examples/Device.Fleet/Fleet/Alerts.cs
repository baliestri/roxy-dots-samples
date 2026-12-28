// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace DeviceFleet.Fleet;

/// <summary>What is wrong with a device.</summary>
[Flags]
public enum Alerts {
  None = 0,
  HighTemperature = 1,
  LowBattery = 2,
  Offline = 4
}
