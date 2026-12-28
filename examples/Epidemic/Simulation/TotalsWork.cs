// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Entities;

namespace Epidemic.Simulation;

/// <summary>Adds up the agents in each state. Every chunk is counted apart, and touches the shared totals once.</summary>
public sealed class TotalsWork : IReadChunkWork {
  private int _infectious;
  private int _recovered;
  private int _susceptible;

  public void Execute(QueryReadChunk chunk) {
    var totals = new CellTotals();
    foreach (ref readonly var health in chunk.Read<Health>()) totals.Add(health.State);

    Interlocked.Add(ref _susceptible, totals.Susceptible);
    Interlocked.Add(ref _infectious, totals.Infectious);
    Interlocked.Add(ref _recovered, totals.Recovered);
  }

  /// <summary>Returns the totals of a finished traversal, and starts again from zero.</summary>
  public DayTotals Take(int day) {
    var totals = new DayTotals(day, _susceptible, _infectious, _recovered);
    _susceptible = 0;
    _infectious = 0;
    _recovered = 0;
    return totals;
  }
}
