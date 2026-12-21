// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Rendering;

[StructLayout(LayoutKind.Sequential)]
public struct RenderInstance {
  public float PosX;
  public float PosY;
  public float PosZ;
  public float Yaw;
  public float ScaleX;
  public float ScaleY;
  public float ScaleZ;
  public uint TintRgba;
  public uint MeshId;
  public uint MaterialId;
  public uint PickingId;
  public uint VisualFlags;
}
