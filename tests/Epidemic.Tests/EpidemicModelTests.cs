// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Epidemic.Simulation;

namespace Epidemic.Tests;

public sealed class EpidemicModelTests {
  private const int SIDE = 10;

  [Fact]
  public void Local_moves_reach_the_cells_around_and_stop_at_the_edges() {
    Assert.Equal([44, 45, 46, 54, 55, 56, 64, 65, 66], CellsReachedFrom(55));
    Assert.Equal([0, 1, 10, 11], CellsReachedFrom(0));
    Assert.Equal([88, 89, 98, 99], CellsReachedFrom(99));
  }

  [Fact]
  public void Uniform_moves_reach_every_cell() {
    var step = new DayStep { Seed = 1, Day = 1, Mixing = Mixing.Uniform, Side = SIDE };
    var cells = Enumerable.Range(0, 10_000).Select(agent => EpidemicModel.Move(in step, (uint)agent, 0));
    Assert.Equal(Enumerable.Range(0, SIDE * SIDE), cells.Distinct().Order());
  }

  [Fact]
  public void Agents_only_move_forward_through_the_states() {
    var step = new DayStep { Seed = 1, Day = 1, Side = SIDE, RecoveryProbability = 1 };
    Assert.Equal(HealthState.Susceptible, EpidemicModel.Progress(in step, 0, HealthState.Susceptible, 0));
    Assert.Equal(HealthState.Infectious, EpidemicModel.Progress(in step, 0, HealthState.Susceptible, 1));
    Assert.Equal(HealthState.Recovered, EpidemicModel.Progress(in step, 0, HealthState.Infectious, 0));
    Assert.Equal(HealthState.Recovered, EpidemicModel.Progress(in step, 0, HealthState.Recovered, 1));
  }

  private static int[] CellsReachedFrom(int cell)
    => [
      .. Enumerable.Range(1, 1_000)
        .Select(day =>
          EpidemicModel.Move(new DayStep { Seed = 1, Day = (uint)day, Mixing = Mixing.Local, Side = SIDE }, 7, cell))
        .Distinct()
        .Order()
    ];
}
