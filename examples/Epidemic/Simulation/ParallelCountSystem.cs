// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using Roxy.Entities;
using Roxy.Entities.Collections;

namespace Epidemic.Simulation;

/// <summary>Counts like <see cref="CountSystem" />, with the chunks spread over the workers of the runtime.</summary>
[System]
[Parallel]
[SuppressMessage("Roxy", "ROXY0124",
  Justification = "Every thread writes the shared counts, and each write is atomic.")]
[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
public readonly partial struct ParallelCountSystem(NativeArray<int> infectious) : ISystem {
  public void Execute(in Cell cell, in Health health) {
    if (health.State == HealthState.Infectious) {
      Interlocked.Increment(ref infectious[cell.Index]);
    }
  }
}
