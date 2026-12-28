// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace DeviceFleet.Fleet;

/// <summary>
///   Keeps one object per device in a concurrent dictionary, and holds the lock of a device while it uses it. Threads can
///   call any member at the same time, except that only one at a time takes the alert changes.
/// </summary>
public sealed class DictionaryFleet(FleetLimits limits, long openedAt) : IDeviceFleet {
  private readonly List<AlertChange> _changes = [];
  private readonly Lock _creation = new();
  private readonly ConcurrentDictionary<uint, Device> _devices = new();
  private long _applied;
  private int _count;
  private long _ignored;

  public void Apply(ReadOnlySpan<DeviceReading> readings, long now) {
    var ignored = 0;
    foreach (ref readonly var reading in readings) {
      if (!TryGetOrCreate(reading.Device, out var device)) {
        ignored++;
        continue;
      }

      lock (device) {
        device.Reading = reading;
        device.ReceivedAt = now;
        device.Change(device.Alerts & ~Alerts.Offline, now);
      }
    }

    Interlocked.Add(ref _applied, readings.Length - ignored);
    Interlocked.Add(ref _ignored, ignored);
  }

  public void Evaluate(long now) {
    foreach (var (_, device) in _devices)
      lock (device) {
        if ((device.Alerts & Alerts.Offline) == Alerts.None) {
          device.Change(FleetRules.Evaluate(device.Alerts, device.Reading.Temperature, device.Reading.Battery), now);
        }
      }
  }

  public void DetectOffline(long now) {
    foreach (var (_, device) in _devices)
      lock (device) {
        if (FleetRules.IsSilent(device.ReceivedAt, openedAt, now, limits.OfflineAfter)) {
          device.Change(device.Alerts | Alerts.Offline, now);
        }
      }
  }

  public FleetSummary Summarize() {
    var totals = new FleetTotals();
    foreach (var (_, device) in _devices)
      lock (device) {
        totals.Add(device.Reading.Temperature, device.Alerts);
      }

    return totals.ToSummary(new ReadingCounts(Interlocked.Read(ref _applied), Interlocked.Read(ref _ignored)));
  }

  public IReadOnlyList<AlertChange> TakeAlertChanges() {
    _changes.Clear();
    foreach (var (number, device) in _devices) {
      AlertChange change;
      lock (device) {
        if (!device.HasChanged) {
          continue;
        }

        device.HasChanged = false;
        change = new AlertChange(number, device.Alerts, device.AlertsAt);
      }

      _changes.Add(change);
    }

    _changes.Sort(static (left, right) => left.Device.CompareTo(right.Device));
    return _changes;
  }

  public bool TryGet(uint device, out DeviceState state) {
    if (!_devices.TryGetValue(device, out var found)) {
      state = default;
      return false;
    }

    lock (found) {
      state = new DeviceState(found.Reading, found.ReceivedAt, found.Alerts, found.AlertsAt);
      return true;
    }
  }

  public void Dispose() {
    // Nothing to release. The fleet in a World has native memory.
  }

  private bool TryGetOrCreate(uint number, [NotNullWhen(true)] out Device? device) {
    if (_devices.TryGetValue(number, out device)) {
      return true;
    }

    // One thread at a time creates, so that the fleet never has one device too many or too few.
    lock (_creation) {
      return TryCreate(number, out device);
    }
  }

  private bool TryCreate(uint number, [NotNullWhen(true)] out Device? device) {
    // Another thread may have created it in the meantime.
    if (_devices.TryGetValue(number, out device)) {
      return true;
    }

    if (_count == limits.MaximumDevices) {
      return false;
    }

    device = new Device();
    _devices[number] = device;
    _count++;
    return true;
  }

  private sealed class Device {
    public Alerts Alerts { get; private set; }
    public long AlertsAt { get; private set; }
    public bool HasChanged { get; set; }
    public DeviceReading Reading { get; set; }
    public long ReceivedAt { get; set; }

    public void Change(Alerts alerts, long now) {
      if (alerts == Alerts) {
        return;
      }

      Alerts = alerts;
      AlertsAt = now;
      HasChanged = true;
    }
  }
}
