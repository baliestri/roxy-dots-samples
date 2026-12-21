// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Roxy.Examples.Games.Core;

public enum GameAction {
  Reset = 0,
  SaveSnapshot = 1,
  LoadSnapshot = 2,
  RewindStep = 3,
  ToggleTool = 4,
  CloneSector = 5,
  LoadBlueprint = 6,
  SpawnWave = 7
}
