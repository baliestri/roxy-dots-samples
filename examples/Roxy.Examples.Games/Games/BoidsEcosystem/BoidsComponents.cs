// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Roxy.Examples.Games.Games.BoidsEcosystem;

internal static class BoidsComponents {
  [Tag]
  internal readonly struct BoidTag : IComponent;

  [Tag]
  internal readonly struct PredatorTag : IComponent;

  [Tag]
  internal readonly struct FoodTag : IComponent;

  [Tag]
  internal readonly struct ObstacleTag : IComponent;

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct BoidMotion(float x, float y, float vx, float vy) : IComponent {
    public float X = x;
    public float Y = y;
    public float Vx = vx;
    public float Vy = vy;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct BoidVitals(float energy, int eatenCount) : IComponent {
    public float Energy = energy;
    public int EatenCount = eatenCount;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct ObstacleBody(float x, float y, float radius) : IComponent {
    public float X = x;
    public float Y = y;
    public float Radius = radius;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct BoidsStepState {
    public float Dt;
    public float Width;
    public float Height;
    public int ToolMode;
    public int FoodEatenTotal;
  }
}
