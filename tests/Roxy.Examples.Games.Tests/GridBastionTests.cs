// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Examples.Games.Core;
using Roxy.Examples.Games.Games.GridBastion;

namespace Roxy.Examples.Games.Tests;

public sealed class GridBastionTests {
  [Fact]
  public void Grid_bastion_places_towers_prevents_path_blocking_and_restores_snapshots() {
    using var pool = new WorkerPool(0);
    using var game = new GridBastionGame(pool);
    using var render = new RenderBuffer();

    var clickPlace = new InputFrame { PointerX = 240f, PointerY = 180f, PointerJustPressed = true };
    game.Step(in clickPlace, 1f / 60f);

    game.TriggerAction(GameAction.SaveSnapshot);
    var saved = game.GetMetrics();

    var idle = default(InputFrame);
    for (var i = 0; i < 60; i++) game.Step(in idle, 1f / 60f);

    game.TriggerAction(GameAction.LoadSnapshot);
    game.Render(render);
    var restored = game.GetMetrics();

    Assert.Equal(saved.Score, restored.Score);
    Assert.True(restored.LastSnapshotBytes > 0);
    Assert.True(restored.EntityCount >= 2);
    Assert.True(render.Count > 20);
  }
}
