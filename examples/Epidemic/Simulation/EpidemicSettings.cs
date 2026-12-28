// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Epidemic.Simulation;

/// <summary>What defines an epidemic. Equal settings give equal epidemics.</summary>
/// <param name="Agents">The population.</param>
/// <param name="Seed">Chooses the random numbers.</param>
/// <param name="Beta">New infections per infectious agent and day, while everyone else is susceptible.</param>
/// <param name="Gamma">Recoveries per infectious agent and day.</param>
/// <param name="Mixing">How agents move.</param>
public sealed record EpidemicSettings(int Agents, uint Seed, double Beta, double Gamma, Mixing Mixing) {
  private const int AGENTS_PER_CELL = 16;

  /// <summary>The cells on each edge of the map.</summary>
  public int Side { get; } = (int)Math.Ceiling(Math.Sqrt((double)Agents / AGENTS_PER_CELL));

  public int CellCount => Side * Side;

  /// <summary>The average number of agents in a cell.</summary>
  public double Density => (double)Agents / CellCount;
}
