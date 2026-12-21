// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Examples.Games.Games.BoidsEcosystem;
using Roxy.Examples.Games.Games.ChronoBricks;
using Roxy.Examples.Games.Games.GridBastion;
using Roxy.Examples.Games.Games.SignalRelay;
using Roxy.Examples.Games.Games.SwarmSurvival;
using Roxy.Examples.Games.Games.VectorAsteroids;

namespace Roxy.Examples.Games.Core;

public static class GameCatalog {
  public static GameHost CreateHost()
    => new(
      static workers => new SwarmSurvivalGame(workers),
      static workers => new ChronoBricksGame(workers),
      static workers => new GridBastionGame(workers),
      static workers => new VectorAsteroidsGame(workers),
      static workers => new BoidsEcosystemGame(workers),
      static workers => new SignalRelayGame(workers));
}
