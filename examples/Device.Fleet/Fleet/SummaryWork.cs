// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Entities;

namespace DeviceFleet.Fleet;

/// <summary>Adds up the devices. Every chunk is counted apart, and touches the shared totals once.</summary>
public sealed class SummaryWork : IReadChunkWork {
  private readonly Lock _lock = new();
  private FleetTotals _totals = new();

  public void Execute(QueryReadChunk chunk) {
    var totals = new FleetTotals();
    var readings = chunk.Read<Reading>();
    var alerts = chunk.Read<Alert>();
    for (var row = 0; row < readings.Length; row++) totals.Add(readings[row].Temperature, alerts[row].Active);

    lock (_lock) {
      _totals.Add(in totals);
    }
  }

  /// <summary>Returns the totals of a finished traversal, and starts again from zero.</summary>
  public FleetTotals Take() {
    lock (_lock) {
      var totals = _totals;
      _totals = new FleetTotals();
      return totals;
    }
  }
}
