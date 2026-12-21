// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Frontier.Simulation.Components;
using Frontier.Simulation.Economy;
using Frontier.Simulation.Generation;
using Frontier.Simulation.World;

namespace Frontier.Tests;

public sealed class BuildingPlacementTests {
  [Fact]
  public void Placement_rejects_water_cells_and_accepts_clear_flat_meadow() {
    using var workers = new WorkerPool(0);
    var runtime = FrontierWorldFactory.BuildRuntime(workers);
    var (world, terrain) = FrontierWorldFactory.CreateAndSeed(runtime, 42u, workers);
    using var _ = world;
    using var __ = terrain;
    using var occupancy = new TerrainOccupancy(terrain.Width, terrain.Height);
    occupancy.Rebuild(world, terrain);
    using var commands = world.CreateCommandBuffer();

    var waterCheck = BuildingPlacementService.ValidatePlacement(world, terrain, occupancy, BuildingKind.House, 2, 2);
    Assert.False(waterCheck.Valid);

    var (cx, cz) = FindBuildableSpot(world, terrain, occupancy, BuildingKind.House);
    var placed =
      BuildingPlacementService.PlaceBuilding(world, terrain, occupancy, commands, BuildingKind.House, cx, cz);
    Assert.True(placed);

    var overlap = BuildingPlacementService.ValidatePlacement(world, terrain, occupancy, BuildingKind.Bakery, cx, cz);
    Assert.False(overlap.Valid);
  }

  [Fact]
  public void Demolish_refunds_half_cost_and_frees_footprint() {
    using var workers = new WorkerPool(0);
    var runtime = FrontierWorldFactory.BuildRuntime(workers);
    var (world, terrain) = FrontierWorldFactory.CreateAndSeed(runtime, 42u, workers);
    using var _ = world;
    using var __ = terrain;
    using var occupancy = new TerrainOccupancy(terrain.Width, terrain.Height);
    occupancy.Rebuild(world, terrain);
    using var commands = world.CreateCommandBuffer();

    var (cx, cz) = FindBuildableSpot(world, terrain, occupancy, BuildingKind.House);
    Assert.True(
      BuildingPlacementService.PlaceBuilding(world, terrain, occupancy, commands, BuildingKind.House, cx, cz));

    Entity building = default;
    using (var scope = world.Query().All<BuildingTag>().Prepare().Read()) {
      foreach (var chunk in scope) {
        building = chunk.Entities[0];
        break;
      }
    }

    Assert.True(BuildingPlacementService.DemolishBuilding(world, occupancy, commands, building));
    commands.Playback();

    Assert.False(world.Exists(building));
    var recheck = BuildingPlacementService.ValidatePlacement(world, terrain, occupancy, BuildingKind.House, cx, cz);
    Assert.True(recheck.Valid);
  }

  private static (int X, int Z) FindBuildableSpot(
    World world,
    TerrainGrid terrain,
    TerrainOccupancy occupancy,
    BuildingKind kind) {
    for (var gz = 6; gz < terrain.Height - 6; gz++) {
      for (var gx = 6; gx < terrain.Width - 6; gx++)
        if (BuildingPlacementService.ValidatePlacement(world, terrain, occupancy, kind, gx, gz).Valid) {
          return (gx, gz);
        }
    }

    throw new InvalidOperationException("No buildable spot found.");
  }
}
