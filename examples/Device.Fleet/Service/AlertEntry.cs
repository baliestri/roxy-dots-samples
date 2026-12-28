// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Fleet;

namespace DeviceFleet.Service;

/// <summary>A change of alerts, as the API shows it.</summary>
/// <param name="Device">The number of the device.</param>
/// <param name="Alerts">The names of every alert that was active after the change. Empty when all were cleared.</param>
/// <param name="At">When it happened.</param>
public sealed record AlertEntry(uint Device, IReadOnlyList<string> Alerts, DateTimeOffset At) {
  // One list for each combination, because the same few repeat all the time.
  private readonly static string[][] _names = [.. Enumerable.Range(0, 8).Select(value => ListNames((Alerts)value))];

  public static AlertEntry From(AlertChange change)
    => new(change.Device, NamesOf(change.Alerts), DateTimeOffset.FromUnixTimeMilliseconds(change.At));

  public static IReadOnlyList<string> NamesOf(Alerts alerts)
    => _names[(int)alerts];

  private static string[] ListNames(Alerts alerts) {
    var names = new List<string>();
    if (alerts.HasFlag(Fleet.Alerts.HighTemperature)) {
      names.Add("highTemperature");
    }

    if (alerts.HasFlag(Fleet.Alerts.LowBattery)) {
      names.Add("lowBattery");
    }

    if (alerts.HasFlag(Fleet.Alerts.Offline)) {
      names.Add("offline");
    }

    return [.. names];
  }
}
