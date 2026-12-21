// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Frontier.Simulation.Components;

public enum TaskState : byte {
  Idle = 0,
  MovingToNode = 1,
  Gathering = 2,
  ReturningToCamp = 3,
  Resting = 4,
  MovingToSite = 5,
  Constructing = 6
}
