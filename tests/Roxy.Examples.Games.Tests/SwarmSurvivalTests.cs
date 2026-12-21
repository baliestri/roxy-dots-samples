// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Examples.Games.Core;
using Roxy.Examples.Games.Games.SwarmSurvival;

namespace Roxy.Examples.Games.Tests;

public sealed class SwarmSurvivalTests {
  [Fact]
  public void Swarm_survival_spawns_waves_advances_jobs_and_renders_entities() {
    using var pool = new WorkerPool(0);
    using var game = new SwarmSurvivalGame(pool);
    using var render = new RenderBuffer();

    var input = new InputFrame { MoveX = 1f, MoveY = 0f };
    for (var frame = 0; frame < 180; frame++) game.Step(in input, 1f / 60f);

    game.TriggerAction(GameAction.SpawnWave);
    game.Render(render);
    var metrics = game.GetMetrics();

    Assert.True(metrics.EntityCount > 10);
    Assert.True(metrics.TotalCommandsApplied > 0);
    Assert.True(render.Count > 10);
    Assert.NotEqual("Lost", metrics.Status, StringComparer.Ordinal);
  }
}
