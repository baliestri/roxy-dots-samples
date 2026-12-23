// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using Roxy.Entities;

namespace CrowdSample.Simulation;

/// <summary>Moves each walker, like <see cref="WalkSystem" />, with the chunks spread over the workers of the runtime.</summary>
[System]
[Parallel]
[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
public readonly partial struct ParallelWalkSystem : ISystem {
  public void Execute(ref Position position, ref Velocity velocity, [Resource] in WalkStep step)
    => Field.Walk(ref position.X, ref position.Y, ref velocity.X, ref velocity.Y, step.Seconds);
}
