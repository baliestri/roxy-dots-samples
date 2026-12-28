// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Entities;

namespace Epidemic.Simulation;

/// <summary>The state of an agent. A value and not a tag per state, so that changing it moves nothing.</summary>
[Component]
public struct Health : IComponent {
  public HealthState State;
}
