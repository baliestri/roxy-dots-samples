// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Roxy.Examples.Games.Games.SwarmSurvival;

internal static class SwarmComponents {
  [Tag]
  internal readonly struct SwarmPlayerTag : IComponent;

  [Tag]
  internal readonly struct SwarmEnemyTag : IComponent;

  [Tag]
  internal readonly struct SwarmProjectileTag : IComponent;

  [Tag]
  internal readonly struct SwarmOrbTag : IComponent;

  [Tag]
  internal readonly struct SwarmParticleTag : IComponent;

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct SwarmPosition(float x, float y) : IComponent {
    public float X = x;
    public float Y = y;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct SwarmVelocity(float vx, float vy) : IComponent {
    public float Vx = vx;
    public float Vy = vy;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct SwarmEnemyBody(float speed, float radius, int hp, int maxHp) : IComponent {
    public float Speed = speed;
    public float Radius = radius;
    public int Hp = hp;
    public int MaxHp = maxHp;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct SwarmArmor(float reduction) : IComponent {
    public float Reduction = reduction;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct SwarmBurn(float remainingSeconds, float dpsAccumulator) : IComponent {
    public float RemainingSeconds = remainingSeconds;
    public float DpsAccumulator = dpsAccumulator;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct SwarmProjectile(float lifeSeconds, int damage, int pierce) : IComponent {
    public float LifeSeconds = lifeSeconds;
    public int Damage = damage;
    public int Pierce = pierce;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct SwarmXpOrb(int value) : IComponent {
    public int Value = value;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct SwarmParticle(float life, float maxLife, uint rgba) : IComponent {
    public float Life = life;
    public float MaxLife = maxLife;
    public uint Rgba = rgba;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct SwarmState {
    public int Wave;
    public int Level;
    public int Xp;
    public int NextLevelXp;
    public int Hp;
    public int MaxHp;
    public int Kills;
    public float FireCooldown;
    public float WaveTimer;
    public float HitCooldown;
    public uint RngState;
  }
}
