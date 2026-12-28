// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace DeviceFleet.Fleet;

/// <summary>The devices and their alerts. Times are Unix milliseconds, and never go back.</summary>
public interface IDeviceFleet : IDisposable {
  /// <summary>
  ///   Stores the last reading of each device. An unknown device is created, unless the fleet is full, and an offline one
  ///   comes back.
  /// </summary>
  void Apply(ReadOnlySpan<DeviceReading> readings, long now);

  /// <summary>Raises and clears the alerts of the online devices.</summary>
  void Evaluate(long now);

  /// <summary>Makes silent devices offline. Their other alerts stay, because nothing new is known about them.</summary>
  void DetectOffline(long now);

  FleetSummary Summarize();

  /// <summary>Returns the alerts that changed since the last call, by device. The next call reuses the list.</summary>
  IReadOnlyList<AlertChange> TakeAlertChanges();

  bool TryGet(uint device, out DeviceState state);
}
