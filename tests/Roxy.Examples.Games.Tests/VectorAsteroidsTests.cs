// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Examples.Games.Core;
using Roxy.Examples.Games.Games.VectorAsteroids;

namespace Roxy.Examples.Games.Tests;

public sealed class VectorAsteroidsTests {
  [Fact]
  public void Vector_asteroids_fires_bullets_activates_shield_and_tracks_command_playback() {
    using var pool = new WorkerPool(0);
    using var game = new VectorAsteroidsGame(pool);
    using var render = new RenderBuffer();

    var fireAndShield = new InputFrame {
      MoveX = 1f,
      MoveY = -1f,
      ActionPrimary = true,
      ActionSecondary = true
    };

    for (var i = 0; i < 60; i++) game.Step(in fireAndShield, 1f / 60f);

    game.TriggerAction(GameAction.SpawnWave);
    game.Render(render);

    var metrics = game.GetMetrics();
    Assert.True(metrics.EntityCount >= 6);
    Assert.True(metrics.TotalCommandsApplied > 0);
    Assert.True(render.Count > 5);
  }
}
