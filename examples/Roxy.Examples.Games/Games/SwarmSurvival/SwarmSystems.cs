// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using static Roxy.Examples.Games.Games.SwarmSurvival.SwarmComponents;

namespace Roxy.Examples.Games.Games.SwarmSurvival;

[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
internal static partial class SwarmSystems {
  internal static uint ApplyArmorScale(OptionalRead<SwarmArmor> armor, int rawDamage) {
    var scale = armor.HasValue ? Math.Clamp(1f - armor.Value.Reduction, 0.2f, 1f) : 1f;
    return (uint)Math.Max(1, (int)MathF.Round(rawDamage * scale));
  }

  [System]
  [Parallel]
  [WithAll<SwarmParticleTag>]
  [StructLayout(LayoutKind.Auto)]
  internal readonly partial struct ParticleDecaySystem(float dt) : ISystem {
    public void Execute(Entity entity, ref SwarmPosition pos, ref SwarmVelocity vel, ref SwarmParticle particle,
      CommandBuffer commands) {
      pos.X += vel.Vx * dt;
      pos.Y += vel.Vy * dt;
      vel.Vx *= 0.94f;
      vel.Vy *= 0.94f;
      particle.Life -= dt;
      if (particle.Life <= 0f) {
        commands.Destroy(entity);
      }
    }
  }

  [System]
  [WithAll<SwarmEnemyTag>]
  [StructLayout(LayoutKind.Auto)]
  internal readonly partial struct BurnDotSystem(float dt, uint rngSeed) : ISystem {
    public void Execute(Entity entity, in SwarmPosition pos, ref SwarmEnemyBody body, OptionalRead<SwarmArmor> armor,
      OptionalWrite<SwarmBurn> burn, CommandBuffer commands) {
      if (!burn.HasValue) {
        return;
      }

      ref var burnValue = ref burn.Value;
      if (burnValue.RemainingSeconds <= 0f) {
        return;
      }

      burnValue.RemainingSeconds -= dt;
      var armorScale = armor.HasValue ? Math.Clamp(1f - armor.Value.Reduction, 0.2f, 1f) : 1f;
      burnValue.DpsAccumulator += 18f * armorScale * dt;
      if (burnValue.DpsAccumulator < 1f) {
        return;
      }

      var dmg = (int)burnValue.DpsAccumulator;
      burnValue.DpsAccumulator -= dmg;
      body.Hp -= dmg;
      if (body.Hp <= 0) {
        SpawnXpOrb(pos.X, pos.Y, commands, rngSeed);
        commands.Destroy(entity);
      }
    }

    private static void SpawnXpOrb(float x, float y, CommandBuffer commands, uint seed) {
      var orb = commands.Create();
      commands.Add<SwarmOrbTag>(orb);
      commands.Add(orb, new SwarmPosition(x, y));
      commands.Add(orb, new SwarmXpOrb((seed & 3u) == 0u ? 3 : 1));
    }
  }

  [System]
  [WithAll<SwarmOrbTag>]
  [StructLayout(LayoutKind.Auto)]
  internal readonly partial struct OrbMagnetSystem(float playerX, float playerY, float dt) : ISystem {
    public void Execute(ref SwarmPosition pos) {
      var dx = playerX - pos.X;
      var dy = playerY - pos.Y;
      var d2 = dx * dx + dy * dy;
      if (d2 is <= 1e-4f or > 130f * 130f) {
        return;
      }

      var inv = 1f / MathF.Sqrt(d2);
      pos.X += dx * inv * 240f * dt;
      pos.Y += dy * inv * 240f * dt;
    }
  }
}
