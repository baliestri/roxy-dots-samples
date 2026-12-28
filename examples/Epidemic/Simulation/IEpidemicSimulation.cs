// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Epidemic.Simulation;

/// <summary>An epidemic that advances one day at a time.</summary>
public interface IEpidemicSimulation : IDisposable {
  /// <summary>The current day and its totals.</summary>
  DayTotals Totals { get; }

  void Step();

  /// <summary>Counts the agents of each cell, by rows, into one element per cell.</summary>
  void CopyMap(Span<CellTotals> cells);
}
