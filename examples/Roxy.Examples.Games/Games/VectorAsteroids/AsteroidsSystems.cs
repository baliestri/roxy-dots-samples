// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Roxy.Examples.Games.Core;
using static Roxy.Examples.Games.Games.VectorAsteroids.AsteroidsComponents;
using static Roxy.Examples.Games.Games.VectorAsteroids.AsteroidsExternalTags;

namespace Roxy.Examples.Games.Games.VectorAsteroids;

[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
internal static partial class AsteroidsSystems {
  internal static float WrapCoord(float value, float limit) {
    if (value < 0f) {
      return value + limit;
    }

    return value >= limit ? value - limit : value;
  }

  [System]
  [WithAll<ShipTag>]
  [StructLayout(LayoutKind.Auto)]
  internal readonly partial struct ShipControlSystem : ISystem {
    public void Execute(Entity entity, ref ShipPose pose, ref ShipShield shield, [Input] in AsteroidStepInput input,
      CommandBuffer commands) {
      pose.Angle += input.Turn * 3.8f * input.Dt;
      var thrusting = input.Thrust > 0.05f;
      if (thrusting) {
        pose.Vx += MathF.Cos(pose.Angle) * 260f * input.Thrust * input.Dt;
        pose.Vy += MathF.Sin(pose.Angle) * 260f * input.Thrust * input.Dt;
      }

      pose.Vx *= 0.992f;
      pose.Vy *= 0.992f;
      pose.X = WrapCoord(pose.X + pose.Vx * input.Dt, RenderBuffer.LOGICAL_WIDTH);
      pose.Y = WrapCoord(pose.Y + pose.Vy * input.Dt, RenderBuffer.LOGICAL_HEIGHT);

      commands.SetEnabled<ThrusterActive>(entity, thrusting);

      if (shield.InvulnTimer > 0f) {
        shield.InvulnTimer = MathF.Max(0f, shield.InvulnTimer - input.Dt);
      }

      var shieldEnabled = input.ShieldRequested && shield.Energy > 0.05f;
      shield.Energy = shieldEnabled
        ? MathF.Max(0f, shield.Energy - input.Dt * 0.65f)
        : MathF.Min(shield.MaxEnergy, shield.Energy + input.Dt * 0.25f);
      commands.SetEnabled<ShieldActive>(entity, shieldEnabled);
    }
  }

  [System]
  [WithAny<ExternalAsteroidTag>]
  [WithAny<SaucerTag>]
  [WithAll<BodyMotion>]
  [StructLayout(LayoutKind.Auto)]
  internal readonly partial struct SpaceWrapSystem : ISystem {
    public void Execute(ref BodyMotion motion, [Input] in AsteroidStepInput input) {
      motion.X = WrapCoord(motion.X + motion.Vx * input.Dt, RenderBuffer.LOGICAL_WIDTH);
      motion.Y = WrapCoord(motion.Y + motion.Vy * input.Dt, RenderBuffer.LOGICAL_HEIGHT);
    }
  }

  [System]
  [WithAll<ShipTag>]
  [WithNone<ShieldActive>]
  [StructLayout(LayoutKind.Auto)]
  internal readonly partial struct ShipVulnerabilityProbeSystem : ISystem {
    public void Execute([Resource] ref AsteroidHazardProbe probe)
      => probe.VulnerableShips++;
  }
}
