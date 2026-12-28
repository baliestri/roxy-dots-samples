// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Fleet;
using DeviceFleet.Service;

namespace DeviceFleet.Tests;

public sealed class SimulatedDevicesTests {
  [Fact]
  public void Every_device_that_is_not_silent_reports_once_per_interval() {
    var devices = new SimulatedDevices(1_000, TimeSpan.FromSeconds(10));
    var readings = new List<DeviceReading>();
    for (var tick = 1; tick <= 100; tick++) {
      var batches = devices.TakeDue(TimeSpan.FromMilliseconds(tick * 100)).ToArray();
      Assert.InRange(batches.Sum(batch => batch.Length), 9, 10);
      readings.AddRange(batches.SelectMany(batch => batch));
    }

    Assert.Equal(readings.Count, readings.Select(reading => reading.Device).Distinct().Count());
    Assert.InRange(readings.Count, 995, 1_000);
  }

  [Fact]
  public void After_a_pause_each_device_reports_once_in_valid_batches() {
    var devices = new SimulatedDevices(25_000, TimeSpan.FromSeconds(1));
    var batches = devices.TakeDue(TimeSpan.FromHours(1)).ToArray();
    Assert.Equal(3, batches.Length);
    Assert.All(batches, batch => Assert.Null(ReadingValidator.FindProblem(batch)));
    Assert.InRange(batches.Sum(batch => batch.Length), 24_875, 25_000);
    Assert.Empty(devices.TakeDue(TimeSpan.FromHours(1)));
  }

  [Fact]
  public void Every_alert_appears_within_a_minute_and_is_cleared_later() {
    var limits = new FleetLimits(10_000, 30_000);
    using var fleet = new WorldFleet(limits, 0, 0);
    var devices = new SimulatedDevices(limits.MaximumDevices, TimeSpan.FromSeconds(10));
    var raised = Alerts.None;
    var cleared = 0;
    for (var second = 1; second <= 180; second++) {
      var now = second * 1_000L;
      foreach (var batch in devices.TakeDue(TimeSpan.FromSeconds(second))) fleet.Apply(batch, now);

      fleet.Evaluate(now);
      fleet.DetectOffline(now);
      var changes = fleet.TakeAlertChanges();
      cleared += changes.Count(change => change.Alerts == Alerts.None);
      if (second <= 60) {
        raised = changes.Aggregate(raised, (alerts, change) => alerts | change.Alerts);
      }
    }

    Assert.Equal(Alerts.HighTemperature | Alerts.LowBattery | Alerts.Offline, raised);

    // Each of the 150 unusual devices recovers at least once in two minutes.
    Assert.True(cleared >= 150, $"Only {cleared} were cleared.");
  }
}
