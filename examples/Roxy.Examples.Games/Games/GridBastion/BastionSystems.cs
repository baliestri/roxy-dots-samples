// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using static Roxy.Examples.Games.Games.GridBastion.BastionComponents;

namespace Roxy.Examples.Games.Games.GridBastion;

[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
internal static partial class BastionSystems {
  [System]
  [WithAll<BastionTowerTag>]
  [StructLayout(LayoutKind.Auto)]
  internal readonly partial struct TowerCooldownSystem : ISystem {
    public void Execute(ref BastionTower tower, [Resource] in BastionState state) {
      if (tower.Cooldown > 0f) {
        tower.Cooldown = MathF.Max(0f, tower.Cooldown - state.StepDt);
      }
    }
  }

  [System]
  [WithAll<BastionSparkTag>]
  [StructLayout(LayoutKind.Auto)]
  internal readonly partial struct SparkDecaySystem : ISystem {
    public void Execute(Entity entity, ref BastionSpark spark, [Resource] in BastionState state,
      CommandBuffer commands) {
      spark.Life -= state.StepDt;
      if (spark.Life <= 0f) {
        commands.Destroy(entity);
      }
    }
  }

  [System]
  [WithAll<BastionCreepTag>]
  [RunBefore<ProjectileAdvanceSystem>]
  [StructLayout(LayoutKind.Auto)]
  internal readonly partial struct CreepAdvanceSystem : ISystem {
    public void Execute(ref BastionCreep creep, [Resource] in BastionState state) {
      creep.X += creep.Vx * creep.Speed * state.StepDt;
      creep.Y += creep.Vy * creep.Speed * state.StepDt;
    }
  }

  [System]
  [WithAll<BastionProjectileTag>]
  [RunAfter<CreepAdvanceSystem>]
  [StructLayout(LayoutKind.Auto)]
  internal readonly partial struct ProjectileAdvanceSystem : ISystem {
    public void Execute(Entity entity, ref BastionProjectile proj, [Resource] in BastionState state,
      CommandBuffer commands) {
      proj.X += proj.Vx * state.StepDt;
      proj.Y += proj.Vy * state.StepDt;
      proj.Life -= state.StepDt;
      if (proj.Life <= 0f) {
        commands.Destroy(entity);
      }
    }
  }
}
