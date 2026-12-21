// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Examples.Games.Core;

namespace Roxy.Examples.Games.Tests;

public sealed class GameHostAndRenderBufferTests {
  [Fact]
  public void Render_buffer_writes_contiguous_commands_and_clears_without_losing_capacity() {
    using var buffer = new RenderBuffer();
    buffer.AddFilledRect(10f, 20f, 30f, 40f, RenderCommand.Color(0, 170, 255));
    buffer.AddCircle(100f, 120f, 15f, 2f, RenderCommand.Color(255, 255, 255));

    Assert.Equal(2, buffer.Count);
    Assert.Equal(2 * RenderCommand.BYTE_SIZE, buffer.AsBytes().Length);

    buffer.Clear();
    Assert.Equal(0, buffer.Count);
    Assert.Empty(buffer.AsBytes().ToArray());
  }

  [Fact]
  public void Tracking_allocator_accounts_live_peak_and_zero_after_free() {
    var allocator = new TrackingAllocator();
    var ptr = allocator.Allocate(1024, 16);

    Assert.Equal(1024ul, allocator.AllocatedBytes);
    Assert.Equal(1024ul, allocator.PeakBytes);
    Assert.Equal(1L, allocator.AllocationCount);
    Assert.Equal(1, allocator.ActiveAllocations);

    allocator.Free(ptr);
    Assert.Equal(0ul, allocator.AllocatedBytes);
    Assert.Equal(1024ul, allocator.PeakBytes);
    Assert.Equal(0, allocator.ActiveAllocations);
  }

  [Fact]
  public void Game_host_switches_across_all_six_mini_games_and_recovers_clamped_steps() {
    using var host = GameCatalog.CreateHost();
    Assert.Equal(6, host.Catalog.Count);

    foreach (var entry in host.Catalog) {
      Assert.True(host.SelectGame(entry.Id));
      Assert.Equal(entry.Id, host.ActiveGameId, StringComparer.Ordinal);

      var input = new InputFrame
        { MoveX = 0.5f, MoveY = -0.5f, PointerX = 300f, PointerY = 200f, PointerJustPressed = true };
      for (var frame = 0; frame < 15; frame++) {
        host.StepAndRender(in input, 0.25f);
        input.PointerJustPressed = false;
      }

      Assert.Null(host.LastError);
      Assert.True(host.GetRenderCommandCount() > 0);
      Assert.True(host.GetRenderBytes().Length >= host.GetRenderCommandCount() * RenderCommand.BYTE_SIZE);
      Assert.True(host.GetMetrics().EntityCount > 0);
    }
  }
}
