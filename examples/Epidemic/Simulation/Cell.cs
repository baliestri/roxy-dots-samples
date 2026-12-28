// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Entities;

namespace Epidemic.Simulation;

/// <summary>The cell where an agent is, counted by rows.</summary>
[Component]
public struct Cell : IComponent {
  public int Index;
}
