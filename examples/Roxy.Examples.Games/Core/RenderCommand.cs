// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Roxy.Examples.Games.Core;

[StructLayout(LayoutKind.Sequential)]
public struct RenderCommand {
  public const int BYTE_SIZE = 36;

  public int Kind;
  public float X;
  public float Y;
  public float W;
  public float H;
  public float Angle;
  public float Thickness;
  public uint Rgba;
  public int Aux;

  public static uint Color(byte r, byte g, byte b, byte a = 255)
    => (uint)r << 24 | (uint)g << 16 | (uint)b << 8 | a;

  internal static RenderCommand Create(RenderPrimitiveKind kind, float x, float y, float w, float h, float angle,
    float thickness, uint rgba, int aux = 0) {
    if (Unsafe.SizeOf<RenderCommand>() != BYTE_SIZE) {
      throw new InvalidOperationException("RenderCommand layout size changed.");
    }

    return new RenderCommand {
      Kind = (int)kind,
      X = x,
      Y = y,
      W = w,
      H = h,
      Angle = angle,
      Thickness = thickness,
      Rgba = rgba,
      Aux = aux
    };
  }
}
