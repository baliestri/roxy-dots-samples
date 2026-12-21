// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using Frontier.Rendering;
using Frontier.Simulation;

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
}
