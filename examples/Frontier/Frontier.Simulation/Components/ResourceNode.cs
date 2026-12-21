// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Simulation.Components;

[StructLayout(LayoutKind.Sequential)]
[Component]
public struct ResourceNode : IComponent {
  public ResourceKind Kind;
  public int Remaining;
  public int MaxAmount;
  public float GatherDuration;
  public float RegenCooldown;
  public float RegenTimer;
}
