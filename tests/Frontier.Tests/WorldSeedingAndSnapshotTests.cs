// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using Frontier.Simulation.Components;
using Frontier.Simulation.Generation;
using Frontier.Simulation.World;
using Roxy.Entities.Serialization;

namespace Frontier.Tests;

public sealed class WorldSeedingAndSnapshotTests {
  [Fact]
  public void World_seeding_spawns_twelve_colonists_camp_and_resource_nodes() {
    using var workers = new WorkerPool(0);
    var runtime = FrontierWorldFactory.BuildRuntime(workers);
    var (world, terrain) = FrontierWorldFactory.CreateAndSeed(runtime, 42u, workers);
    using var _ = world;
    using var __ = terrain;

    using (var read = world.Read()) {
      var stockpile = read.Resource<ColonyStockpile>();
      var metadata = read.Resource<IslandMetadata>();

      Assert.Equal(12, stockpile.ColonistCount);
      Assert.Equal(42u, metadata.Seed);
    }

    Assert.Equal(12, CountEntities(world.Query().All<ColonistTag>().Prepare()));
    Assert.True(CountEntities(world.Query().All<ResourceNode>().Prepare()) > 20);
  }

  [Fact]
  public void World_snapshot_round_trip_preserves_resources_and_colonist_count() {
    using var workers = new WorkerPool(0);
    var runtime = FrontierWorldFactory.BuildRuntime(workers);
    var (world, terrain) = FrontierWorldFactory.CreateAndSeed(runtime, 77u, workers);
    using var _ = terrain;

    var writer = new ArrayBufferWriter<byte>(8192);
    WorldSnapshot.Write(world, writer, new SnapshotOptions { IncludeResources = true });
    var initialEntities = world.GetStatistics().EntityCount;
    world.Dispose();

    using var restored = runtime.CreateWorld();
    WorldSnapshot.Read(restored, writer.WrittenSpan, new SnapshotOptions { IncludeResources = true });

    using var read = restored.Read();
    Assert.Equal(initialEntities, restored.GetStatistics().EntityCount);
    Assert.Equal(77u, read.Resource<IslandMetadata>().Seed);
    Assert.Equal(12, read.Resource<ColonyStockpile>().ColonistCount);
  }

  private static int CountEntities(PreparedQuery query) {
    var total = 0;
    using var scope = query.Read();
    foreach (var chunk in scope) total += chunk.Entities.Length;

    return total;
  }
}
