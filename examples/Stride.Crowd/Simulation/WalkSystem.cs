// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using Roxy.Entities;
using Roxy.Entities.Stride;

namespace CrowdSample.Simulation;

/// <summary>Moves each walker and turns it around at the edge of the field.</summary>
[System]
[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
public readonly partial struct WalkSystem : ISystem {
  public void Execute(ref InstanceTransform transform, ref Velocity velocity, [Resource] in WalkStep step) {
    transform.OriginX += velocity.X * step.Seconds;
    transform.OriginZ += velocity.Z * step.Seconds;
    if (MathF.Abs(transform.OriginX) > step.HalfExtent) {
      velocity.X = MathF.CopySign(velocity.X, -transform.OriginX);
    }

    if (MathF.Abs(transform.OriginZ) > step.HalfExtent) {
      velocity.Z = MathF.CopySign(velocity.Z, -transform.OriginZ);
    }
  }
}
