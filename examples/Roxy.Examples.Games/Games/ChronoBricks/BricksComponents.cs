// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Roxy.Examples.Games.Games.ChronoBricks;

internal static class BricksComponents {
  [Tag]
  internal readonly struct BrickTag : IComponent;

  [Tag]
  internal readonly struct BallTag : IComponent;

  [Tag]
  internal readonly struct PaddleTag : IComponent;

  [Tag]
  internal readonly struct PowerUpTag : IComponent;

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct BrickPos(float x, float y, float w, float h) : IComponent {
    public float X = x;
    public float Y = y;
    public float W = w;
    public float H = h;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct BrickHealth(int hitsRemaining, int maxHits, uint baseColor, float flashTimer) : IComponent {
    public int HitsRemaining = hitsRemaining;
    public int MaxHits = maxHits;
    public uint BaseColor = baseColor;
    public float FlashTimer = flashTimer;
  }

  [Component]
  internal struct BrickActive : IEnableableComponent;

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct BrickFlash(float remaining) : IComponent {
    public float Remaining = remaining;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct BallState(float x, float y, float vx, float vy, float radius) : IComponent {
    public float X = x;
    public float Y = y;
    public float Vx = vx;
    public float Vy = vy;
    public float Radius = radius;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct PaddleState(float x, float y, float halfWidth) : IComponent {
    public float X = x;
    public float Y = y;
    public float HalfWidth = halfWidth;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct PowerUpState(float x, float y, float vy, int kind) : IComponent {
    public float X = x;
    public float Y = y;
    public float Vy = vy;
    public int Kind = kind;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct BricksGameState {
    public int Score;
    public int Lives;
    public int Level;
    public int RemainingBricks;
    public int FrameCounter;
    public float WideTimer;
  }
}
