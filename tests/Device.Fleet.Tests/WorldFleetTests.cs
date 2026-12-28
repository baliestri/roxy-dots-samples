// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using DeviceFleet.Fleet;

namespace DeviceFleet.Tests;

public sealed class WorldFleetTests : FleetTests {
  // Enough for several times the chunks that a parallel run needs to use another thread.
  private const int DEVICES = 20_000;

  private readonly static FleetLimits _limits = new(DEVICES, 5_000);

  protected override IDeviceFleet Create(FleetLimits limits)
    => new WorldFleet(limits, 0, 0);

  [Theory]
  [InlineData(0)]
  [InlineData(3)]
  public void It_agrees_with_the_dictionary(int workers) {
    using var world = new WorldFleet(_limits, 0, workers);
    using var dictionary = new DictionaryFleet(_limits, 0);
    var seen = Alerts.None;
    foreach (var (readings, now) in Traffic(60)) {
      Step(world, readings, now);
      Step(dictionary, readings, now);
      var changes = dictionary.TakeAlertChanges();
      Assert.Equal(changes, world.TakeAlertChanges());
      Assert.Equal(dictionary.Summarize(), world.Summarize());
      seen = changes.Aggregate(seen, (alerts, change) => alerts | change.Alerts);
    }

    Assert.Equal(Alerts.HighTemperature | Alerts.LowBattery | Alerts.Offline, seen);
    for (var device = 1u; device <= DEVICES + 10; device++) {
      Assert.Equal(dictionary.TryGet(device, out var expected), world.TryGet(device, out var actual));
      Assert.Equal(expected, actual);
    }
  }

  [Theory]
  [InlineData(0)]
  [InlineData(3)]
  public void Sweeping_allocates_nothing(int workers) {
    using var fleet = new WorldFleet(_limits, 0, workers);
    var traffic = Traffic(60).ToArray();

    // The first round grows the buffers. The second one grows them again, because every device comes back at once.
    Run(0);
    Run(1);

    var before = GC.GetAllocatedBytesForCurrentThread();
    Run(2);
    Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    return;

    void Run(int round) {
      foreach (var (readings, now) in traffic) {
        Step(fleet, readings, now + round * 60_000);
        fleet.Summarize();
        fleet.TakeAlertChanges();
      }
    }
  }

  [Theory]
  [InlineData(0)]
  [InlineData(3)]
  public void A_restored_fleet_goes_on_like_the_saved_one(int workers) {
    var traffic = Traffic(60).ToArray();
    using var saved = new WorldFleet(_limits, 0, workers);
    foreach (var (readings, now) in traffic.Take(30)) {
      Step(saved, readings, now);
      saved.TakeAlertChanges();
    }

    using var restored = WorldFleet.Restore(SnapshotOf(saved), _limits, 0, workers);
    Assert.Equal(saved.Summarize() with { Readings = default }, restored.Summarize());
    Assert.Equal(saved.ListActiveAlerts().OrderBy(change => change.Device),
      restored.ListActiveAlerts().OrderBy(change => change.Device));
    Assert.Empty(restored.TakeAlertChanges());
    saved.TakeAlertChanges();
    foreach (var (readings, now) in traffic.Skip(30)) {
      Step(saved, readings, now);
      Step(restored, readings, now);
      Assert.Equal(saved.TakeAlertChanges(), restored.TakeAlertChanges());
      Assert.Equal(saved.Summarize() with { Readings = default }, restored.Summarize() with { Readings = default });
    }
  }

  [Fact]
  public void Silence_from_before_a_restart_does_not_count() {
    using var saved = new WorldFleet(_limits, 0, 0);
    saved.Apply([new DeviceReading(1, 20, 50)], 1_000);

    using var restored = WorldFleet.Restore(SnapshotOf(saved), _limits, 100_000, 0);
    restored.DetectOffline(104_999);
    Assert.Equal(1, restored.Summarize().Online);
    restored.DetectOffline(105_000);
    Assert.Equal(0, restored.Summarize().Online);
    Assert.True(restored.TryGet(1, out var state));
    Assert.Equal(1_000, state.ReceivedAt);
  }

  [Theory]
  [InlineData(0)]
  [InlineData(10)]
  [InlineData(1_000)]
  public void A_damaged_snapshot_is_refused(int length) {
    using var saved = new WorldFleet(_limits, 0, 0);
    saved.Apply(Traffic(1).First().Readings, 0);
    var snapshot = SnapshotOf(saved).AsMemory(0, length);
    Assert.Throws<InvalidDataException>(() => WorldFleet.Restore(snapshot.Span, _limits, 0, 0));
  }

  private static void Step(IDeviceFleet fleet, DeviceReading[] readings, long now) {
    fleet.Apply(readings, now);
    fleet.Evaluate(now);
    fleet.DetectOffline(now);
  }

  private static byte[] SnapshotOf(WorldFleet fleet) {
    var buffer = new ArrayBufferWriter<byte>();
    fleet.Save(buffer);
    return buffer.WrittenSpan.ToArray();
  }

  /// <summary>Half a second between steps. The first one has every device, and a few devices too many.</summary>
  private static IEnumerable<(DeviceReading[] Readings, long Now)> Traffic(int steps) {
    var random = new Random(42);
    yield return ([.. Enumerable.Range(1, DEVICES + 10).Select(device => Next((uint)device))], 1);
    for (var step = 1; step < steps; step++)
      yield return ([.. Enumerable.Range(0, DEVICES / 5).Select(_ => Next((uint)random.Next(1, DEVICES + 10)))],
        step * 500L);

    yield break;

    DeviceReading Next(uint device) {
      return new DeviceReading(device, 60 + random.NextSingle() * 25, 10 + random.NextSingle() * 90);
    }
  }
}
