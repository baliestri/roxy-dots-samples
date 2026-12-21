// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Simulation.Components;

[StructLayout(LayoutKind.Sequential)]
[Component]
public struct ColonistTask : IComponent {
  public TaskState State;
  public Entity TargetEntity;
  public float TargetX;
  public float TargetZ;
  public float Progress;
}
