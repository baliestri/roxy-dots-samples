// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Simulation.Components;

[StructLayout(LayoutKind.Sequential)]
[Component]
public struct WorldPose : IComponent {
  public float X;
  public float Y;
  public float Z;
  public float Yaw;
  public float ScaleX;
  public float ScaleY;
  public float ScaleZ;
}
