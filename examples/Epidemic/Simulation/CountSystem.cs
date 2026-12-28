// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using Roxy.Entities;
using Roxy.Entities.Collections;

namespace Epidemic.Simulation;

/// <summary>Counts the infectious agents of each cell, on the calling thread.</summary>
[System]
[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
public readonly partial struct CountSystem(NativeArray<int> infectious) : ISystem {
  public void Execute(in Cell cell, in Health health) {
    if (health.State == HealthState.Infectious) {
      infectious[cell.Index]++;
    }
  }
}
