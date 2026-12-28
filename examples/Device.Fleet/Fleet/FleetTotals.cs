// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace DeviceFleet.Fleet;

/// <summary>Adds up devices. Two halves of a fleet give the same totals in any order.</summary>
[StructLayout(LayoutKind.Auto)]
public struct FleetTotals() {
  private const double SCALE = 1000;

  private int _devices;
  private int _highTemperature;
  private float _highest = float.NegativeInfinity;
  private int _lowBattery;
  private float _lowest = float.PositiveInfinity;
  private int _offline;

  // Whole thousandths, because adding fractions in another order gives another sum.
  private long _temperature;

  public void Add(float temperature, Alerts alerts) {
    _devices++;
    if ((alerts & Alerts.HighTemperature) != Alerts.None) {
      _highTemperature++;
    }

    if ((alerts & Alerts.LowBattery) != Alerts.None) {
      _lowBattery++;
    }

    if ((alerts & Alerts.Offline) != Alerts.None) {
      _offline++;
      return;
    }

    _temperature += (long)Math.Round(temperature * SCALE);
    _lowest = Math.Min(_lowest, temperature);
    _highest = Math.Max(_highest, temperature);
  }

  public void Add(in FleetTotals other) {
    _devices += other._devices;
    _highTemperature += other._highTemperature;
    _lowBattery += other._lowBattery;
    _offline += other._offline;
    _temperature += other._temperature;
    _lowest = Math.Min(_lowest, other._lowest);
    _highest = Math.Max(_highest, other._highest);
  }

  public readonly FleetSummary ToSummary(ReadingCounts readings) {
    var online = _devices - _offline;
    TemperatureSummary? temperature = online == 0
      ? null
      : new TemperatureSummary(_temperature / SCALE / online, _lowest, _highest);
    return new FleetSummary(_devices, online, temperature, new AlertCounts(_highTemperature, _lowBattery, _offline),
      readings);
  }
}
