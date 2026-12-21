// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Rendering;

[StructLayout(LayoutKind.Sequential)]
public struct TerrainVertex {
  public float PosX;
  public float PosY;
  public float PosZ;
  public float NormalX;
  public float NormalY;
  public float NormalZ;
  public uint ColorRgba;
  public uint TerrainMask;
}
