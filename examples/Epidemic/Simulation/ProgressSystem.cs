// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using Roxy.Entities;
using Roxy.Entities.Collections;

namespace Epidemic.Simulation;

/// <summary>Infects susceptible agents, and lets infectious ones recover.</summary>
[System]
[Parallel]
[SuppressMessage("Roxy", "ROXY0124",
  Justification = "The probabilities are only read here. The job that writes them has completed.")]
[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
public readonly partial struct ProgressSystem(NativeArray<double> risks) : ISystem {
  public void Execute(in AgentId agent, in Cell cell, ref Health health, [Resource] in DayStep step)
    => health.State = EpidemicModel.Progress(in step, agent.Value, health.State, risks[cell.Index]);
}
