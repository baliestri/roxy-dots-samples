// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Fleet;

namespace DeviceFleet.Tests;

public sealed class FleetRulesTests {
  [Theory]
  [InlineData(79.9f, Alerts.None, Alerts.None)]
  [InlineData(80f, Alerts.None, Alerts.HighTemperature)]
  [InlineData(75f, Alerts.HighTemperature, Alerts.HighTemperature)]
  [InlineData(74.9f, Alerts.HighTemperature, Alerts.None)]
  public void Temperature_raises_at_80_and_clears_below_75(float temperature, Alerts before, Alerts after)
    => Assert.Equal(after, FleetRules.Evaluate(before, temperature, 50));

  [Theory]
  [InlineData(15.1f, Alerts.None, Alerts.None)]
  [InlineData(15f, Alerts.None, Alerts.LowBattery)]
  [InlineData(20f, Alerts.LowBattery, Alerts.LowBattery)]
  [InlineData(20.1f, Alerts.LowBattery, Alerts.None)]
  public void Battery_raises_at_15_and_clears_above_20(float battery, Alerts before, Alerts after)
    => Assert.Equal(after, FleetRules.Evaluate(before, 20, battery));

  [Fact]
  public void A_reading_decides_both_alerts_and_not_the_offline_one()
    => Assert.Equal(Alerts.HighTemperature | Alerts.LowBattery | Alerts.Offline,
      FleetRules.Evaluate(Alerts.Offline, 90, 5));

  [Theory]
  [InlineData(1_000, 0, 30_999, false)]
  [InlineData(1_000, 0, 31_000, true)]
  [InlineData(1_000, 50_000, 79_999, false)]
  [InlineData(1_000, 50_000, 80_000, true)]
  public void Silence_counts_from_the_last_reading_or_from_the_opening(long receivedAt, long openedAt, long now,
    bool isSilent)
    => Assert.Equal(isSilent, FleetRules.IsSilent(receivedAt, openedAt, now, 30_000));
}
