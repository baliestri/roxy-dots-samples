// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Fleet;

namespace DeviceFleet.Tests;

public sealed class ParallelWorldFleetTests : FleetTests {
  protected override IDeviceFleet Create(FleetLimits limits)
    => new WorldFleet(limits, 0, 3);
}
