// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Frontier.Simulation.Generation;

[Flags]
public enum OccupancyFlags : byte {
  None = 0,
  BlockedTerrain = 1,
  Camp = 2,
  ResourceNode = 4,
  Building = 8
}
