// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Roxy.Examples.Games.Games.GridBastion;

internal static class BastionComponents {
  [Tag]
  internal readonly struct BastionTowerTag : IComponent;

  [Tag]
  internal readonly struct BastionCreepTag : IComponent;

  [Tag]
  internal readonly struct BastionProjectileTag : IComponent;

  [Tag]
  internal readonly struct BastionSparkTag : IComponent;

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct BastionGridCell(int col, int row) : IComponent {
    public int Col = col;
    public int Row = row;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct BastionTower(int kind, float cooldown, float range, int damage) : IComponent {
    public int Kind = kind;
    public float Cooldown = cooldown;
    public float Range = range;
    public int Damage = damage;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct BastionCreep(float x, float y, float vx, float vy, float speed, int hp, int maxHp, int reward)
    : IComponent {
    public float X = x;
    public float Y = y;
    public float Vx = vx;
    public float Vy = vy;
    public float Speed = speed;
    public int Hp = hp;
    public int MaxHp = maxHp;
    public int Reward = reward;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct BastionProjectile(float x, float y, float vx, float vy, int damage, float life) : IComponent {
    public float X = x;
    public float Y = y;
    public float Vx = vx;
    public float Vy = vy;
    public int Damage = damage;
    public float Life = life;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct BastionSpark(float x, float y, float life, uint rgba) : IComponent {
    public float X = x;
    public float Y = y;
    public float Life = life;
    public uint Rgba = rgba;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct BastionState {
    public int Gold;
    public int Lives;
    public int Wave;
    public int Score;
    public int SelectedTowerKind;
    public int SellMode;
    public float WaveTimer;
    public float StepDt;
  }
}
