// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using Roxy.Entities;

namespace CrowdSample.Simulation;

/// <summary>Moves each walker and turns it around at the edge of the field.</summary>
[System]
[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
public readonly partial struct WalkSystem : ISystem {
  public void Execute(ref Pose pose, ref Velocity velocity, [Resource] in WalkStep step) {
    pose.X += velocity.X * step.Seconds;
    pose.Z += velocity.Z * step.Seconds;
    if (MathF.Abs(pose.X) > step.HalfExtent) {
      velocity.X = MathF.CopySign(velocity.X, -pose.X);
    }

    if (MathF.Abs(pose.Z) > step.HalfExtent) {
      velocity.Z = MathF.CopySign(velocity.Z, -pose.Z);
    }
  }
}
