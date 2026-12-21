// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Roxy.Examples.Games.Games.VectorAsteroids;

internal static class AsteroidsComponents {
  [Tag]
  internal readonly struct ShipTag : IComponent;

  [Tag]
  internal readonly struct BulletTag : IComponent;

  [Tag]
  internal readonly struct SaucerTag : IComponent;

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct ShipPose(float x, float y, float vx, float vy, float angle) : IComponent {
    public float X = x;
    public float Y = y;
    public float Vx = vx;
    public float Vy = vy;
    public float Angle = angle;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct ShipShield(float energy, float maxEnergy, float invulnTimer) : IComponent {
    public float Energy = energy;
    public float MaxEnergy = maxEnergy;
    public float InvulnTimer = invulnTimer;
  }

  [Component]
  internal struct ShieldActive : IEnableableComponent;

  [Component]
  internal struct ThrusterActive : IEnableableComponent;

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct BodyMotion(float x, float y, float vx, float vy, float radius) : IComponent {
    public float X = x;
    public float Y = y;
    public float Vx = vx;
    public float Vy = vy;
    public float Radius = radius;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct AsteroidBody(int tier) : IComponent {
    public int Tier = tier;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct BulletBody(float life) : IComponent {
    public float Life = life;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct AsteroidStepInput {
    public float Turn;
    public float Thrust;
    public bool ShieldRequested;
    public float Dt;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct AsteroidHazardProbe {
    public int VulnerableShips;
  }
}
