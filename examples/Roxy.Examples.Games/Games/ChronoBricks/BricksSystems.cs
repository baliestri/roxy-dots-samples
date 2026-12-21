// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using static Roxy.Examples.Games.Games.ChronoBricks.BricksComponents;

namespace Roxy.Examples.Games.Games.ChronoBricks;

[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
internal static partial class BricksSystems {
  [System]
  [WithChanged<BrickHealth>]
  [StructLayout(LayoutKind.Auto)]
  internal readonly partial struct BrickHitHighlightSystem : ISystem {
    public void Execute(ref BrickFlash flash)
      => flash.Remaining = 0.16f;
  }

  [System]
  [WithAll<BrickTag>]
  [StructLayout(LayoutKind.Auto)]
  internal readonly partial struct BrickFlashDecaySystem(float dt) : ISystem {
    public void Execute(ref BrickFlash flash) {
      if (flash.Remaining > 0f) {
        flash.Remaining = MathF.Max(0f, flash.Remaining - dt);
      }
    }
  }
}
