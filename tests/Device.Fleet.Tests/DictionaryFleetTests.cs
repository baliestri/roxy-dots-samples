// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Fleet;

namespace DeviceFleet.Tests;

public sealed class DictionaryFleetTests : FleetTests {
  protected override IDeviceFleet Create(FleetLimits limits)
    => new DictionaryFleet(limits, 0);

  [Fact]
  public void Several_threads_can_apply_readings_while_another_sweeps() {
    using var fleet = new DictionaryFleet(new FleetLimits(500, 30_000), 0);
    Use(fleet);

    var summary = fleet.Summarize();
    Assert.Equal(500, summary.Devices);
    Assert.Equal(new ReadingCounts(90_000, 90_000), summary.Readings);
  }

  /// <summary>Twenty sweeps, and 180 batches that are twice as large as the fleet.</summary>
  private static void Use(DictionaryFleet fleet)
    => Parallel.For(0, 200, new ParallelOptions { MaxDegreeOfParallelism = 8 }, step =>
    {
      if (step % 10 == 0) {
        fleet.Evaluate(step);
        fleet.Summarize();
        return;
      }

      fleet.Apply([.. Enumerable.Range(1, 1_000).Select(device => new DeviceReading((uint)device, 20, 50))], step);
    });
}
