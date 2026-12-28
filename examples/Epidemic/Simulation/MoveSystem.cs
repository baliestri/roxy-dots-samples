// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using Roxy.Entities;

namespace Epidemic.Simulation;

/// <summary>Moves every agent.</summary>
[System]
[Parallel]
[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
public readonly partial struct MoveSystem : ISystem {
  public void Execute(in AgentId agent, ref Cell cell, [Resource] in DayStep step)
    => cell.Index = EpidemicModel.Move(in step, agent.Value, cell.Index);
}
