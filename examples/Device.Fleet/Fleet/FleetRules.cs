// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace DeviceFleet.Fleet;

/// <summary>Decides the alerts of a device. Both fleets use these rules, and only store devices differently.</summary>
public static class FleetRules {
  // The gap between raising and clearing keeps a value near the limit from switching an alert on and off.
  private const float HIGH_TEMPERATURE = 80;
  private const float NORMAL_TEMPERATURE = 75;
  private const float LOW_BATTERY = 15;
  private const float NORMAL_BATTERY = 20;

  /// <summary>Returns the alerts after a reading. Offline is not decided here, and stays as it was.</summary>
  public static Alerts Evaluate(Alerts alerts, float temperature, float battery) {
    alerts = temperature switch {
      >= HIGH_TEMPERATURE => alerts | Alerts.HighTemperature,
      < NORMAL_TEMPERATURE => alerts & ~Alerts.HighTemperature,
      var _ => alerts
    };

    return battery switch {
      <= LOW_BATTERY => alerts | Alerts.LowBattery,
      > NORMAL_BATTERY => alerts & ~Alerts.LowBattery,
      var _ => alerts
    };
  }

  /// <summary>
  ///   Says whether a device has been silent for too long. Silence from before the fleet was opened does not count, so a
  ///   restart does not make every device offline.
  /// </summary>
  public static bool IsSilent(long receivedAt, long openedAt, long now, long offlineAfter)
    => now - Math.Max(receivedAt, openedAt) >= offlineAfter;
}
