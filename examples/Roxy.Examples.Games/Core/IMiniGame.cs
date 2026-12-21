// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Roxy.Examples.Games.Core;

public interface IMiniGame : IDisposable {
  GameMetadata Metadata { get; }

  void Step(in InputFrame input, float deltaTime);

  void Render(RenderBuffer buffer);

  void TriggerAction(GameAction action, int argument = 0);

  GameMetrics GetMetrics();
}
