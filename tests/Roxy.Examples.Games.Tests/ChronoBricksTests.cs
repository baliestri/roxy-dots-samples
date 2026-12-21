// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Examples.Games.Core;
using Roxy.Examples.Games.Games.ChronoBricks;

namespace Roxy.Examples.Games.Tests;

public sealed class ChronoBricksTests {
  [Fact]
  public void Chrono_bricks_supports_save_load_and_rewind_snapshots() {
    using var pool = new WorkerPool(0);
    using var game = new ChronoBricksGame(pool);
    using var render = new RenderBuffer();

    game.TriggerAction(GameAction.SaveSnapshot);
    var savedMetrics = game.GetMetrics();

    var input = new InputFrame { MoveX = 1f };
    for (var i = 0; i < 60; i++) game.Step(in input, 1f / 60f);

    game.TriggerAction(GameAction.RewindStep);
    game.TriggerAction(GameAction.LoadSnapshot);
    game.Render(render);

    var restoredMetrics = game.GetMetrics();
    Assert.Equal(savedMetrics.Score, restoredMetrics.Score);
    Assert.Equal(savedMetrics.EntityCount, restoredMetrics.EntityCount);
    Assert.True(restoredMetrics.LastSnapshotBytes > 0);
    Assert.True(render.Count > 10);
  }
}
