// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Epidemic.Simulation;

/// <summary>The rules of the epidemic. Every mode calls these functions, and differs only in how it visits the agents.</summary>
public static class EpidemicModel {
  // The purposes keep two draws of an agent on the same day independent.
  private const ulong CELL_DRAW = 0;
  private const ulong MOVE_DRAW = 1;
  private const ulong HEALTH_DRAW = 2;
  private const ulong DRAWS_PER_DAY = 3;

  /// <summary>The cell where an agent starts.</summary>
  public static int StartCell(uint seed, uint agent, int side)
    => PickCell(Hash(seed, agent, 0, CELL_DRAW), side);

  /// <summary>The state in which an agent starts.</summary>
  public static HealthState StartState(EpidemicSettings settings, uint agent, int cell) {
    if (settings.Mixing == Mixing.Uniform) {
      return agent < settings.Agents / 100 ? HealthState.Infectious : HealthState.Susceptible;
    }

    var center = settings.Side / 2;
    var (row, column) = Math.DivRem(cell, settings.Side);
    return Math.Abs(row - center) <= 1 && Math.Abs(column - center) <= 1
      ? HealthState.Infectious
      : HealthState.Susceptible;
  }

  /// <summary>The cell to which an agent moves.</summary>
  public static int Move(in DayStep step, uint agent, int cell) {
    var hash = Hash(step.Seed, agent, step.Day, MOVE_DRAW);
    if (step.Mixing == Mixing.Uniform) {
      return PickCell(hash, step.Side);
    }

    var (row, column) = Math.DivRem(cell, step.Side);
    row = Math.Clamp(row + PickOffset((uint)(hash >> 32)), 0, step.Side - 1);
    column = Math.Clamp(column + PickOffset((uint)hash), 0, step.Side - 1);
    return row * step.Side + column;
  }

  /// <summary>The probability that a susceptible agent is infected by the infectious agents of its cell.</summary>
  public static double InfectionProbability(int infectious, double beta, double density)
    => 1 - Math.Exp(-beta * infectious / density);

  /// <summary>The probability that an infectious agent recovers.</summary>
  public static double RecoveryProbability(double gamma)
    => 1 - Math.Exp(-gamma);

  /// <summary>The state of an agent at the end of the day.</summary>
  public static HealthState Progress(in DayStep step, uint agent, HealthState state, double infectionProbability) {
    if (state == HealthState.Recovered) {
      return state;
    }

    var probability = state == HealthState.Susceptible ? infectionProbability : step.RecoveryProbability;
    var draw = (Hash(step.Seed, agent, step.Day, HEALTH_DRAW) >> 11) * (1.0 / (1UL << 53));
    return draw < probability ? state + 1 : state;
  }

  // The last step of SplitMix64. Within an epidemic, every agent, day, and purpose gives a different input.
  private static ulong Hash(uint seed, uint agent, uint day, ulong draw) {
    var value = ((ulong)seed << 32 | agent) + (day * DRAWS_PER_DAY + draw + 1) * 0x9E3779B97F4A7C15;
    value = (value ^ value >> 30) * 0xBF58476D1CE4E5B9;
    value = (value ^ value >> 27) * 0x94D049BB133111EB;
    return value ^ value >> 31;
  }

  private static int PickCell(ulong hash, int side)
    => (int)Math.BigMul(hash, (ulong)side * (ulong)side, out var _);

  /// <summary>Turns 32 random bits into -1, 0, or 1.</summary>
  private static int PickOffset(uint bits)
    => (int)((ulong)bits * 3 >> 32) - 1;
}
