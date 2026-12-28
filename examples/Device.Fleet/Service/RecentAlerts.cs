// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Fleet;

namespace DeviceFleet.Service;

/// <summary>Keeps the last changes of alerts.</summary>
public sealed class RecentAlerts {
  public const int CAPACITY = 100;

  private readonly Queue<AlertChange> _changes = new(CAPACITY);

  /// <param name="active">The alerts that are already active, in any order.</param>
  public RecentAlerts(IEnumerable<AlertChange> active)
    => Add([.. active.OrderBy(change => change.At).ThenBy(change => change.Device)]);

  public void Add(IReadOnlyList<AlertChange> changes) {
    for (var index = Math.Max(0, changes.Count - CAPACITY); index < changes.Count; index++) {
      if (_changes.Count == CAPACITY) {
        _changes.Dequeue();
      }

      _changes.Enqueue(changes[index]);
    }
  }

  /// <summary>Returns a copy, with the newest first.</summary>
  public IReadOnlyList<AlertEntry> ToEntries()
    => [.. _changes.Reverse().Select(AlertEntry.From)];
}
