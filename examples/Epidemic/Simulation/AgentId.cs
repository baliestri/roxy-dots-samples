// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Entities;

namespace Epidemic.Simulation;

/// <summary>The number of an agent, which chooses its random numbers.</summary>
[Component]
public struct AgentId : IComponent {
  public uint Value;
}
