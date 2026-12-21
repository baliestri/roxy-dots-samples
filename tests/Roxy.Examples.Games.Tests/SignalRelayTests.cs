// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Examples.Games.Core;
using Roxy.Examples.Games.Games.SignalRelay;

namespace Roxy.Examples.Games.Tests;

public sealed class SignalRelayTests {
  [Fact]
  public void Signal_relay_clones_sector_to_preview_world_and_remaps_entity_links() {
    using var game = new SignalRelayGame();
    using var render = new RenderBuffer();

    game.TriggerAction(GameAction.CloneSector);
    Assert.True(game.VerifyClonedWorldLinksBelongToTargetWorld());

    var input = default(InputFrame);
    for (var i = 0; i < 30; i++) game.Step(in input, 1f / 60f);

    game.Render(render);
    var metrics = game.GetMetrics();
    Assert.True(render.Count > 10);
    Assert.True(metrics.LastSnapshotBytes > 0);
  }
}
