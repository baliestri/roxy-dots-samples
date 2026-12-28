// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Fleet;

namespace DeviceFleet.Service;

/// <summary>
///   Invents the readings of a fleet. Out of every 200 devices, one heats up, one drains its battery, and one goes silent,
///   each for a part of every two minutes.
/// </summary>
public sealed class SimulatedDevices(int devices, TimeSpan reportInterval) {
  private const long CYCLE = 120_000;
  private const uint KINDS = 200;
  private const uint HOT = 1;
  private const uint DRAINING = 2;
  private const uint SILENT = 3;

  private long _sent;

  /// <summary>
  ///   Returns the batches that are due since the last call. Every device has its turn once per interval, and turns are
  ///   spread evenly. After a long pause, each device reports only once.
  /// </summary>
  public IEnumerable<DeviceReading[]> TakeDue(TimeSpan elapsed) {
    var due = (long)(elapsed / reportInterval * devices);
    var next = Math.Max(_sent, due - devices);
    _sent = due;
    while (next < due) {
      var end = Math.Min(due, next + ReadingValidator.MAXIMUM_READINGS);
      var batch = new List<DeviceReading>((int)(end - next));
      for (; next < end; next++)
        if (Read((uint)(next % devices) + 1, (long)elapsed.TotalMilliseconds) is { } reading) {
          batch.Add(reading);
        }

      if (batch.Count > 0) {
        yield return [.. batch];
      }
    }
  }

  /// <summary>Returns what a device reports at a time, or null while it is silent.</summary>
  private static DeviceReading? Read(uint device, long milliseconds) {
    // A different start for each device. Multiplying by a large odd number scatters neighbors.
    var offset = unchecked(device * 2_654_435_761u) % CYCLE;
    var phase = (float)((milliseconds + offset) % CYCLE) / CYCLE;

    // From 0 to 1 and back.
    var wave = 1 - Math.Abs(2 * phase - 1);
    return (device % KINDS) switch {
      HOT => new DeviceReading(device, 20 + 75 * wave, 90),
      DRAINING => new DeviceReading(device, 20, 100 - 95 * wave),
      SILENT when phase < 0.5f => null,
      var _ => new DeviceReading(device, 18 + 8 * wave, 60 + 40 * wave)
    };
  }
}
