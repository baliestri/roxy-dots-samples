// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using Frontier.Rendering;
using Frontier.Simulation;
using Frontier.Simulation.Components;

namespace Frontier.Tests;

public sealed class RenderExtractionTests {
  [Fact]
  public void Render_structs_match_wgsl_aligned_byte_layouts() {
    Assert.Equal(32, Marshal.SizeOf<TerrainVertex>());
    Assert.Equal(48, Marshal.SizeOf<RenderInstance>());
    Assert.Equal(16, Marshal.SizeOf<RenderMeshBatch>());
    Assert.Equal(80, Marshal.SizeOf<RenderEnvironmentState>());
    Assert.Equal(16, (int)Marshal.OffsetOf<RenderInstance>(nameof(RenderInstance.ScaleX)));
    Assert.Equal(32, (int)Marshal.OffsetOf<RenderInstance>(nameof(RenderInstance.MeshId)));
  }

  [Fact]
  public void Extractor_builds_terrain_once_per_revision_and_resolves_picking_ids() {
    using var workers = new WorkerPool(0);
    using var sim = new FrontierSimulation(42u, workers);
    using var extractor = new RenderExtractor();

    extractor.Extract(sim, default);
    var firstVertices = extractor.TerrainVertexCount;
    var firstInstances = extractor.InstanceCount;
    Assert.True(firstVertices > 0);
    Assert.True(firstInstances >= 12);
    Assert.True(extractor.BatchCount > 0);

    var target = extractor.ResolvePickingEntity(1u);
    Assert.NotEqual(default, target);
    Assert.Equal(default, extractor.ResolvePickingEntity(0u));
  }

  [Fact]
  public void Building_construction_and_upgrade_emit_scaffold_and_tiered_mesh_batches() {
    using var workers = new WorkerPool(0);
    using var sim = new FrontierSimulation(42u, workers);
    using var extractor = new RenderExtractor();

    ColonyStockpile s;
    using (var read = sim.World.Read()) {
      s = read.Resource<ColonyStockpile>();
    }

    s.Wood = 90;
    s.Stone = 90;
    s.Planks = 60;
    s.CutStone = 60;
    s.Rations = 40;
    sim.World.SetResource(in s);

    var (cx, cz) = sim.Terrain.WorldToCell(s.CampX, s.CampZ);
    var (gx, gz) = FindSpotNear(sim, cx, cz);
    Assert.True(sim.TryPlaceBuilding(BuildingKind.Market, gx, gz));

    extractor.Extract(sim, default);
    var batches = MemoryMarshal.Cast<byte, RenderMeshBatch>(extractor.BatchBytes).ToArray();
    Assert.Contains(batches, static b => b.MeshId == (uint)MeshKind.Scaffold);

    for (var i = 0; i < 1200; i++) sim.Step(1f / 60f);
    Entity market = default;
    using (var scope = sim.World.Query().All<BuildingTag>().Prepare().Read()) {
      foreach (var chunk in scope) market = chunk.Entities[0];
    }

    Assert.True(sim.TryUpgradeBuilding(market));
    for (var i = 0; i < 1200; i++) sim.Step(1f / 60f);

    extractor.Extract(sim, market);
    var lv2Batches = MemoryMarshal.Cast<byte, RenderMeshBatch>(extractor.BatchBytes).ToArray();
    Assert.Contains(lv2Batches, static b => b.MeshId == (uint)MeshKind.MarketLv2);
  }

  private static (int X, int Z) FindSpotNear(FrontierSimulation sim, int cx, int cz) {
    var bestDist = int.MaxValue;
    var best = (0, 0);
    for (var z = 8; z < sim.Terrain.Height - 8; z++)
      for (var x = 8; x < sim.Terrain.Width - 8; x++)
        if (sim.ValidatePlacement(BuildingKind.Market, x, z).Valid) {
          var d = (x - cx) * (x - cx) + (z - cz) * (z - cz);
          if (d < bestDist) {
            bestDist = d;
            best = (x, z);
          }
        }

    return best;
  }
}
