// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Epidemic.Simulation;

namespace Epidemic.Tests;

public sealed class SimulationTests {
  // Enough for several times the chunks that a parallel run needs to use another thread.
  private const int AGENTS = 50_000;

  [Theory]
  [InlineData(Mixing.Local)]
  [InlineData(Mixing.Uniform)]
  public void Every_mode_simulates_the_same_epidemic(Mixing mixing) {
    var settings = Settings(mixing);
    using var systems = EpidemicSimulation.Create(SimulationMode.Systems, settings);
    using var parallel = EpidemicSimulation.Create(SimulationMode.Parallel, settings);
    using var objects = EpidemicSimulation.Create(SimulationMode.Objects, settings);
    var start = objects.Totals;
    Assert.Equal(objects.Totals, systems.Totals);
    Assert.Equal(objects.Totals, parallel.Totals);
    for (var day = 1; day <= 60; day++) {
      systems.Step();
      parallel.Step();
      objects.Step();
      Assert.Equal(day, objects.Totals.Day);
      Assert.Equal(objects.Totals, systems.Totals);
      Assert.Equal(objects.Totals, parallel.Totals);
    }

    Assert.True(objects.Totals.Recovered > start.Infectious);
    Assert.Equal(MapOf(objects, settings), MapOf(systems, settings));
    Assert.Equal(MapOf(objects, settings), MapOf(parallel, settings));
  }

  [Theory]
  [InlineData(1)]
  [InlineData(2)]
  [InlineData(5)]
  public void The_number_of_workers_changes_nothing(int workers) {
    var settings = Settings(Mixing.Local);
    using var alone = new WorldSimulation(settings, 0);
    using var helped = new WorldSimulation(settings, workers);
    for (var day = 0; day < 60; day++) {
      alone.Step();
      helped.Step();
      Assert.Equal(alone.Totals, helped.Totals);
    }

    Assert.Equal(MapOf(alone, settings), MapOf(helped, settings));
  }

  [Theory]
  [InlineData(Mixing.Local)]
  [InlineData(Mixing.Uniform)]
  public void Nobody_is_lost_and_nobody_goes_back(Mixing mixing) {
    var settings = Settings(mixing);
    using var simulation = new WorldSimulation(settings, 0);
    var before = simulation.Totals;
    for (var day = 0; day < 100; day++) {
      simulation.Step();
      var totals = simulation.Totals;
      Assert.Equal(AGENTS, totals.Susceptible + totals.Infectious + totals.Recovered);
      Assert.True(totals.Susceptible <= before.Susceptible);
      Assert.True(totals.Recovered >= before.Recovered);
      before = totals;
    }

    // An agent outside the map would have no cell to be counted in.
    Assert.Equal(AGENTS, MapOf(simulation, settings).Sum(cell => cell.Susceptible + cell.Infectious + cell.Recovered));
  }

  [Theory]
  [InlineData(Mixing.Local)]
  [InlineData(Mixing.Uniform)]
  public void Without_infection_only_the_first_agents_recover(Mixing mixing) {
    using var simulation = new WorldSimulation(Settings(mixing) with { Beta = 0 }, 0);
    var start = simulation.Totals;
    for (var day = 0; day < 30; day++) simulation.Step();

    Assert.True(start.Infectious > 0);
    Assert.Equal(start.Susceptible, simulation.Totals.Susceptible);
    Assert.True(simulation.Totals.Recovered > 0);
  }

  [Fact]
  public void Without_recovery_nobody_recovers() {
    using var simulation = new WorldSimulation(Settings(Mixing.Uniform) with { Gamma = 0 }, 0);
    for (var day = 0; day < 30; day++) simulation.Step();

    Assert.Equal(0, simulation.Totals.Recovered);
    Assert.True(simulation.Totals.Infectious > AGENTS / 2);
  }

  [Theory]
  [InlineData(0)]
  [InlineData(3)]
  public void A_day_allocates_nothing(int workers) {
    using var simulation = new WorldSimulation(Settings(Mixing.Uniform), workers);
    Run(50);

    var before = GC.GetAllocatedBytesForCurrentThread();
    Run(50);
    Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    return;

    void Run(int days) {
      for (var day = 0; day < days; day++) simulation.Step();
    }
  }

  private static EpidemicSettings Settings(Mixing mixing)
    => new(AGENTS, 42, 0.4, 0.1, mixing);

  private static CellTotals[] MapOf(IEpidemicSimulation simulation, EpidemicSettings settings) {
    var cells = new CellTotals[settings.CellCount];
    simulation.CopyMap(cells);
    return cells;
  }
}
