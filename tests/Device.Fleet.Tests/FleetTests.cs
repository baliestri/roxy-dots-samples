// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Fleet;

namespace DeviceFleet.Tests;

/// <summary>What every fleet does. Each way of storing the devices runs all of it.</summary>
public abstract class FleetTests {
  private const long OFFLINE_AFTER = 30_000;

  [Fact]
  public void An_empty_fleet_has_no_temperature() {
    using var fleet = Create(10);
    Assert.Equal(new FleetSummary(0, 0, null, default, default), fleet.Summarize());
    Assert.False(fleet.TryGet(1, out var _));
  }

  [Fact]
  public void The_last_reading_of_a_device_wins() {
    using var fleet = Create(10);
    fleet.Apply([new DeviceReading(7, 20, 90), new DeviceReading(8, 30, 80), new DeviceReading(7, 21, 89)], 5);

    Assert.True(fleet.TryGet(7, out var state));
    Assert.Equal(new DeviceState(new DeviceReading(7, 21, 89), 5, Alerts.None, 0), state);
    Assert.Equal(
      new FleetSummary(2, 2, new TemperatureSummary(25.5, 21, 30), default, new ReadingCounts(3, 0)),
      fleet.Summarize());
  }

  [Fact]
  public void A_full_fleet_ignores_new_devices_and_keeps_the_known_ones() {
    using var fleet = Create(2);
    fleet.Apply([Normal(1), Normal(2), Normal(3), new DeviceReading(1, 40, 50)], 0);

    Assert.False(fleet.TryGet(3, out var _));
    Assert.True(fleet.TryGet(1, out var state));
    Assert.Equal(40, state.Reading.Temperature);
    Assert.Equal(new ReadingCounts(3, 1), fleet.Summarize().Readings);
  }

  [Fact]
  public void An_alert_is_reported_once_when_it_is_raised_and_once_when_it_is_cleared() {
    using var fleet = Create(10);
    fleet.Apply([new DeviceReading(2, 85, 50), Normal(1), new DeviceReading(3, 90, 10)], 0);
    fleet.Evaluate(1);
    Assert.Equal(
      [
        new AlertChange(2, Alerts.HighTemperature, 1),
        new AlertChange(3, Alerts.HighTemperature | Alerts.LowBattery, 1)
      ],
      fleet.TakeAlertChanges());
    Assert.Equal(new AlertCounts(2, 1, 0), fleet.Summarize().Alerts);

    fleet.Evaluate(2);
    Assert.Empty(fleet.TakeAlertChanges());

    fleet.Apply([new DeviceReading(2, 77, 50)], 3);
    fleet.Evaluate(3);
    Assert.Empty(fleet.TakeAlertChanges());

    fleet.Apply([Normal(2)], 4);
    fleet.Evaluate(4);
    Assert.Equal([new AlertChange(2, Alerts.None, 4)], fleet.TakeAlertChanges());
  }

  [Fact]
  public void A_silent_device_goes_offline_once_and_comes_back_with_a_reading() {
    using var fleet = Create(10);
    fleet.Apply([new DeviceReading(1, 90, 50), Normal(2)], 0);
    fleet.Evaluate(0);
    fleet.Apply([Normal(2)], 1_000);
    fleet.TakeAlertChanges();

    fleet.DetectOffline(OFFLINE_AFTER - 1);
    Assert.Empty(fleet.TakeAlertChanges());
    fleet.DetectOffline(OFFLINE_AFTER);
    fleet.DetectOffline(OFFLINE_AFTER + 1);

    // The temperature alert stays, and the temperature itself leaves the summary.
    Assert.Equal([new AlertChange(1, Alerts.HighTemperature | Alerts.Offline, OFFLINE_AFTER)],
      fleet.TakeAlertChanges());
    var summary = fleet.Summarize();
    Assert.Equal((2, 1, 20f), (summary.Devices, summary.Online, summary.Temperature?.Highest));
    Assert.Equal(new AlertCounts(1, 0, 1), summary.Alerts);

    fleet.Apply([Normal(1)], OFFLINE_AFTER + 2);
    fleet.Evaluate(OFFLINE_AFTER + 2);
    Assert.Equal([new AlertChange(1, Alerts.None, OFFLINE_AFTER + 2)], fleet.TakeAlertChanges());
    Assert.Equal(2, fleet.Summarize().Online);
  }

  protected abstract IDeviceFleet Create(FleetLimits limits);

  private static DeviceReading Normal(uint device)
    => new(device, 20, 50);

  private IDeviceFleet Create(int maximum)
    => Create(new FleetLimits(maximum, OFFLINE_AFTER));
}
