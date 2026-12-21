// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Frontier.Simulation;
using Frontier.Simulation.Components;

namespace Frontier.Tests;

public sealed class SimulationSystemsTests {
  [Fact]
  public void Simulation_advances_day_night_and_colonists_harvest_resources() {
    using var workers = new WorkerPool(0);
    using var sim = new FrontierSimulation(42u, workers);

    int startTotal;
    float startTimeOfDay;
    using (var read = sim.World.Read()) {
      var stock = read.Resource<ColonyStockpile>();
      startTotal = stock.Wood + stock.Stone + stock.Food;
      startTimeOfDay = read.Resource<SimulationClock>().TimeOfDay;
    }

    for (var i = 0; i < 1200; i++) sim.Step(1f / 60f);

    using var after = sim.World.Read();
    var endStock = after.Resource<ColonyStockpile>();
    var endClock = after.Resource<SimulationClock>();

    Assert.True(endStock.Wood + endStock.Stone + endStock.Food > startTotal,
      "Colonists should gather and deposit at least one batch into ColonyStockpile.");
    Assert.NotEqual(startTimeOfDay, endClock.TimeOfDay);
    Assert.True(endClock.Tick >= 1200ul);
  }

  [Fact]
  public void Pause_stops_tick_progression_while_speed_multiplier_scales_ticks() {
    using var workers = new WorkerPool(0);
    using var sim = new FrontierSimulation(42u, workers);

    sim.SetTimeControl(true, 1);
    sim.Step(0.1f);
    using (var read = sim.World.Read()) {
      Assert.Equal(0ul, read.Resource<SimulationClock>().Tick);
    }

    sim.SetTimeControl(false, 4);
    sim.Step(1f / 60f);
    using (var read = sim.World.Read()) {
      Assert.Equal(4ul, read.Resource<SimulationClock>().Tick);
    }
  }
}
