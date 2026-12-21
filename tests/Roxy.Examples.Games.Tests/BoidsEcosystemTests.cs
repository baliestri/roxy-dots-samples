// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Examples.Games.Core;
using Roxy.Examples.Games.Games.BoidsEcosystem;

namespace Roxy.Examples.Games.Tests;

public sealed class BoidsEcosystemTests {
  [Fact]
  public void Boids_ecosystem_tracks_native_world_allocations_and_frees_on_dispose() {
    var allocator = new TrackingAllocator();
    using (var game = new BoidsEcosystemGame(allocator)) {
      using var render = new RenderBuffer();
      var placeFood = new InputFrame { PointerX = 480f, PointerY = 270f, PointerJustPressed = true };
      game.Step(in placeFood, 1f / 60f);
      game.Render(render);

      var metrics = game.GetMetrics();
      Assert.True(metrics.NativeAllocatedBytes > 0);
      Assert.True(metrics.EntityCount > 10);
      Assert.True(metrics.ArchetypeCount >= 2);
      Assert.True(metrics.ChunkCount >= 2);
      Assert.True(render.Count > 10);
    }

    Assert.Equal(0ul, allocator.AllocatedBytes);
    Assert.Equal(0, allocator.ActiveAllocations);
  }
}
