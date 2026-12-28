// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using MiniGames.Games.BoidsEcosystem;
using MiniGames.Games.ChronoBricks;
using MiniGames.Games.GridBastion;
using MiniGames.Games.SignalRelay;
using MiniGames.Games.SwarmSurvival;
using MiniGames.Games.VectorAsteroids;

namespace MiniGames.Core;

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
