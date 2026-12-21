// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Frontier.Simulation;
using Frontier.Simulation.Components;
using Frontier.Simulation.Economy;

namespace Frontier.Tests;

public sealed class ProductionAndUpgradeTests {
  [Fact]
  public void House_completion_raises_population_cap_and_recruits_new_colonist() {
    using var workers = new WorkerPool(0);
    using var sim = new FrontierSimulation(42u, workers);
    var (gx, gz) = FindSpot(sim);

    Assert.True(sim.TryPlaceBuilding(BuildingKind.House, gx, gz));
    for (var i = 0; i < 2700; i++) sim.Step(1f / 60f);

    using var read = sim.World.Read();
    var stockpile = read.Resource<ColonyStockpile>();
    Assert.True(stockpile.PopulationCap >= BuildingCatalog.BASE_POPULATION_CAP + 4);
    Assert.True(stockpile.ColonistCount > BuildingCatalog.BASE_POPULATION_CAP);
  }

  [Fact]
  public void Refineries_produce_refined_resources_and_warehouse_expands_cap() {
    using var workers = new WorkerPool(0);
    using var sim = new FrontierSimulation(42u, workers);
    BoostStockpileForTest(sim);

    var spots = FindSpots(sim, 4);
    Assert.True(sim.TryPlaceBuilding(BuildingKind.LumberMill, spots[0].X, spots[0].Z));
    Assert.True(sim.TryPlaceBuilding(BuildingKind.Masonry, spots[1].X, spots[1].Z));
    Assert.True(sim.TryPlaceBuilding(BuildingKind.Bakery, spots[2].X, spots[2].Z));
    Assert.True(sim.TryPlaceBuilding(BuildingKind.Warehouse, spots[3].X, spots[3].Z));

    for (var i = 0; i < 1800; i++) sim.Step(1f / 60f);

    using var read = sim.World.Read();
    var stockpile = read.Resource<ColonyStockpile>();
    Assert.True(stockpile.StorageCap >= BuildingCatalog.BASE_STORAGE_CAP + 80);
    Assert.True(stockpile.Planks > 0);
    Assert.True(stockpile.CutStone > 0);
    Assert.True(stockpile.Rations > 0);
  }

  [Fact]
  public void Upgrading_building_consumes_refined_goods_and_completes_level_2() {
    using var workers = new WorkerPool(0);
    using var sim = new FrontierSimulation(42u, workers);
    BoostStockpileForTest(sim);

    var (gx, gz) = FindSpot(sim);
    Assert.True(sim.TryPlaceBuilding(BuildingKind.House, gx, gz));
    for (var i = 0; i < 1200; i++) sim.Step(1f / 60f);

    var house = FindFirstBuilding(sim);
    Assert.True(sim.TryUpgradeBuilding(house));

    for (var i = 0; i < 1200; i++) sim.Step(1f / 60f);

    using var read = sim.World.Read();
    var state = read.Get<BuildingState>(house);
    Assert.Equal(BuildingPhase.Active, state.Phase);
    Assert.Equal((byte)2, state.Level);
  }

  [Fact]
  public void Active_market_applies_production_speed_bonus() {
    using var workers = new WorkerPool(0);
    using var sim = new FrontierSimulation(42u, workers);
    BoostStockpileForTest(sim);

    var (gx, gz) = FindSpot(sim);
    Assert.True(sim.TryPlaceBuilding(BuildingKind.Market, gx, gz));
    for (var i = 0; i < 1500; i++) sim.Step(1f / 60f);

    using var read = sim.World.Read();
    Assert.Equal(1500, read.Resource<ColonyStockpile>().MarketBonusBps);
  }

  private static void BoostStockpileForTest(FrontierSimulation sim) {
    ColonyStockpile s;
    using (var read = sim.World.Read()) {
      s = read.Resource<ColonyStockpile>();
    }

    s.Wood = 90;
    s.Stone = 90;
    s.Food = 90;
    s.Planks = 60;
    s.CutStone = 60;
    s.Rations = 40;
    sim.World.SetResource(in s);
  }

  private static Entity FindFirstBuilding(FrontierSimulation sim) {
    using var scope = sim.World.Query().All<BuildingTag>().Prepare().Read();
    foreach (var chunk in scope) return chunk.Entities[0];

    throw new InvalidOperationException("No building spawned.");
  }

  private static (int X, int Z) FindSpot(FrontierSimulation sim)
    => FindSpots(sim, 1)[0];

  private static List<(int X, int Z)> FindSpots(FrontierSimulation sim, int count) {
    ColonyStockpile s;
    using (var read = sim.World.Read()) {
      s = read.Resource<ColonyStockpile>();
    }

    var (cx, cz) = sim.Terrain.WorldToCell(s.CampX, s.CampZ);
    var candidates = new List<(int X, int Z, int DistSq)>();
    for (var z = 8; z < sim.Terrain.Height - 8; z += 4)
      for (var x = 8; x < sim.Terrain.Width - 8; x += 4)
        if (sim.ValidatePlacement(BuildingKind.House, x, z).Valid) {
          var dx = x - cx;
          var dz = z - cz;
          candidates.Add((x, z, dx * dx + dz * dz));
        }

    candidates.Sort(static (a, b) => a.DistSq.CompareTo(b.DistSq));
    var result = new List<(int, int)>(count);
    for (var i = 0; i < count && i < candidates.Count; i++) result.Add((candidates[i].X, candidates[i].Z));

    Assert.True(result.Count == count, $"Expected {count} spots, found {result.Count}.");
    return result;
  }
}
