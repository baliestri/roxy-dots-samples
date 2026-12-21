// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Frontier.Simulation.Components;
using Frontier.Simulation.Economy;
using Frontier.Simulation.World;

namespace Frontier.Tests;

public sealed class BuildingCatalogTests {
  [Fact]
  public void Every_building_has_valid_tiers_1_to_3_and_non_empty_costs() {
    foreach (var kind in BuildingCatalog.AllKinds) {
      var def = BuildingCatalog.GetDefinition(kind);
      Assert.Equal(kind, def.Kind);
      Assert.Equal((byte)1, def.HalfExtentCells);

      for (byte level = 1; level <= BuildingCatalog.MAX_LEVEL; level++) {
        var tier = BuildingCatalog.GetTier(kind, level);
        Assert.True(tier.WorkSeconds > 0f);
        Assert.True(tier.Cost.TotalUnits > 0);
      }
    }
  }

  [Fact]
  public void Initial_world_sets_default_storage_and_population_caps() {
    using var workers = new WorkerPool(0);
    var runtime = FrontierWorldFactory.BuildRuntime(workers);
    var (world, terrain) = FrontierWorldFactory.CreateAndSeed(runtime, 42u, workers);
    using var _ = world;
    using var __ = terrain;

    using var read = world.Read();
    var stockpile = read.Resource<ColonyStockpile>();
    Assert.Equal(BuildingCatalog.BASE_STORAGE_CAP, stockpile.StorageCap);
    Assert.Equal(BuildingCatalog.BASE_POPULATION_CAP, stockpile.PopulationCap);
    Assert.Equal(0, stockpile.MarketBonusBps);
  }
}
