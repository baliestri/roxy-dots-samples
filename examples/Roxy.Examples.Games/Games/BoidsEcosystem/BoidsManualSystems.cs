// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using static Roxy.Examples.Games.Games.BoidsEcosystem.BoidsComponents;

namespace Roxy.Examples.Games.Games.BoidsEcosystem;

internal static class BoidsManualSystems {
  private static void ClampSpeed(ref float vx, ref float vy, float minSpeed, float maxSpeed) {
    var speedSq = vx * vx + vy * vy;
    if (speedSq <= 1e-4f) {
      vx = minSpeed;
      vy = 0f;
      return;
    }

    var speed = MathF.Sqrt(speedSq);
    var target = Math.Clamp(speed, minSpeed, maxSpeed);
    vx = vx / speed * target;
    vy = vy / speed * target;
  }

  [StructLayout(LayoutKind.Auto)]
  internal struct BoidFlockingManualSystem : ISystem, ISchedulable<BoidFlockingManualSystem> {
    public static IScheduledSystem Schedule(World world, in BoidFlockingManualSystem system)
      => new PreparedFlockingSystem(world);

    public static void DeclareOrder(ScheduleOrder order)
      => order.Before<BoidIntegrateManualSystem>();

    public static void DeclareAccess(ScheduleAccess access)
      => access.Write<BoidMotion>().ReadResource<BoidsStepState>();

    private sealed class PreparedFlockingSystem : IScheduledSystem {
      private readonly PreparedQuery _boidQuery;
      private readonly List<(Entity Entity, float X, float Y, float Vx, float Vy)> _boidScratch = new(128);
      private readonly PreparedQuery _foodQuery;
      private readonly List<(Entity Entity, float X, float Y)> _foods = new(64);
      private readonly PreparedQuery _obstacleQuery;
      private readonly List<ObstacleBody> _obstacles = new(16);
      private readonly PreparedQuery _predatorQuery;
      private readonly List<(float X, float Y)> _predators = new(16);
      private readonly World _world;

      internal PreparedFlockingSystem(World world) {
        _world = world;
        _boidQuery = world.Query().All<BoidTag>().Write<BoidMotion>().Prepare();
        _predatorQuery = world.Query().All<PredatorTag>().Read<BoidMotion>().Prepare();
        _foodQuery = world.Query().All<FoodTag>().Read<BoidMotion>().Prepare();
        _obstacleQuery = world.Query().All<ObstacleTag>().Read<ObstacleBody>().Prepare();
      }

      public void Run(CommandBuffer commands) {
        BoidsStepState state;
        using (var read = _world.Read()) {
          state = read.Resource<BoidsStepState>();
        }

        SnapshotNeighbors();
        if (_boidScratch.Count == 0) {
          return;
        }

        ComputeNewVelocities(ref state, commands);
        using var write = _boidQuery.Write();
        var cursor = 0;
        foreach (var chunk in write) {
          var motions = chunk.Write<BoidMotion>();
          for (var i = 0; i < motions.Length; i++) {
            motions[i].Vx = _boidScratch[cursor].Vx;
            motions[i].Vy = _boidScratch[cursor].Vy;
            cursor++;
          }
        }
      }

      private void SnapshotNeighbors() {
        _boidScratch.Clear();
        _predators.Clear();
        _foods.Clear();
        _obstacles.Clear();

        using (var boids = _world.Query().All<BoidTag>().Read<BoidMotion>().Prepare().Read()) {
          foreach (var chunk in boids) {
            var entities = chunk.Entities;
            var motions = chunk.Read<BoidMotion>();
            for (var i = 0; i < entities.Length; i++)
              _boidScratch.Add((entities[i], motions[i].X, motions[i].Y, motions[i].Vx, motions[i].Vy));
          }
        }

        using (var preds = _predatorQuery.Read()) {
          foreach (var chunk in preds) {
            var motions = chunk.Read<BoidMotion>();
            for (var i = 0; i < motions.Length; i++) _predators.Add((motions[i].X, motions[i].Y));
          }
        }

        using (var foods = _foodQuery.Read()) {
          foreach (var chunk in foods) {
            var entities = chunk.Entities;
            var motions = chunk.Read<BoidMotion>();
            for (var i = 0; i < entities.Length; i++) _foods.Add((entities[i], motions[i].X, motions[i].Y));
          }
        }

        using var obs = _obstacleQuery.Read();
        foreach (var chunk in obs) {
          foreach (var body in chunk.Read<ObstacleBody>()) _obstacles.Add(body);
        }
      }

      private void ComputeNewVelocities(ref BoidsStepState state, CommandBuffer commands) {
        var eatenFood = _foods.Count <= 64 ? stackalloc bool[_foods.Count] : new bool[_foods.Count];
        for (var i = 0; i < _boidScratch.Count; i++) {
          var b = _boidScratch[i];
          var (ax, ay) = AccumulateFlockForce(i, b.X, b.Y, b.Vx, b.Vy);
          AccumulatePredatorAvoidance(b.X, b.Y, ref ax, ref ay);
          AccumulateObstacleAvoidance(b.X, b.Y, ref ax, ref ay);
          AccumulateFoodSeek(b.Entity, b.X, b.Y, eatenFood, commands, ref ax, ref ay);

          var vx = b.Vx + ax * state.Dt;
          var vy = b.Vy + ay * state.Dt;
          ClampSpeed(ref vx, ref vy, 55f, 165f);
          _boidScratch[i] = (b.Entity, b.X, b.Y, vx, vy);
        }
      }

      private (float Ax, float Ay) AccumulateFlockForce(int selfIndex, float x, float y, float vx, float vy) {
        var sepX = 0f;
        var sepY = 0f;
        var alignX = 0f;
        var alignY = 0f;
        var cohX = 0f;
        var cohY = 0f;
        var neighbors = 0;

        for (var j = 0; j < _boidScratch.Count; j++) {
          if (j == selfIndex) {
            continue;
          }

          var other = _boidScratch[j];
          var dx = other.X - x;
          var dy = other.Y - y;
          var d2 = dx * dx + dy * dy;
          if (d2 is <= 0.01f or > 68f * 68f) {
            continue;
          }

          neighbors++;
          alignX += other.Vx;
          alignY += other.Vy;
          cohX += other.X;
          cohY += other.Y;

          if (d2 < 24f * 24f) {
            var inv = 1f / d2;
            sepX -= dx * inv * 320f;
            sepY -= dy * inv * 320f;
          }
        }

        if (neighbors == 0) {
          return (0f, 0f);
        }

        var invN = 1f / neighbors;
        var ax = sepX + (alignX * invN - vx) * 1.4f + (cohX * invN - x) * 1.2f;
        var ay = sepY + (alignY * invN - vy) * 1.4f + (cohY * invN - y) * 1.2f;
        return (ax, ay);
      }

      private void AccumulatePredatorAvoidance(float x, float y, ref float ax, ref float ay) {
        foreach (var (px, py) in _predators) {
          var dx = x - px;
          var dy = y - py;
          var d2 = dx * dx + dy * dy;
          if (d2 is > 0.01f and < 140f * 140f) {
            var inv = 1f / MathF.Sqrt(d2);
            ax += dx * inv * 460f;
            ay += dy * inv * 460f;
          }
        }
      }

      private void AccumulateObstacleAvoidance(float x, float y, ref float ax, ref float ay) {
        foreach (var ob in _obstacles) {
          var dx = x - ob.X;
          var dy = y - ob.Y;
          var avoidR = ob.Radius + 36f;
          var d2 = dx * dx + dy * dy;
          if (d2 > 0.01f &&
              d2 < avoidR * avoidR) {
            var inv = 1f / MathF.Sqrt(d2);
            ax += dx * inv * 520f;
            ay += dy * inv * 520f;
          }
        }
      }

      private void AccumulateFoodSeek(Entity self, float x, float y, Span<bool> eaten, CommandBuffer commands,
        ref float ax, ref float ay) {
        var bestDistSq = 180f * 180f;
        var bestIdx = -1;
        for (var i = 0; i < _foods.Count; i++) {
          if (eaten[i]) {
            continue;
          }

          var dx = _foods[i].X - x;
          var dy = _foods[i].Y - y;
          var d2 = dx * dx + dy * dy;
          if (d2 < bestDistSq) {
            bestDistSq = d2;
            bestIdx = i;
          }
        }

        if (bestIdx < 0) {
          return;
        }

        var fx = _foods[bestIdx].X - x;
        var fy = _foods[bestIdx].Y - y;
        var dist = MathF.Sqrt(bestDistSq);
        if (dist < 11f) {
          eaten[bestIdx] = true;
          commands.Destroy(_foods[bestIdx].Entity);
          commands.Set(self, new BoidVitals(1f, 1));
          return;
        }

        ax += fx / dist * 220f;
        ay += fy / dist * 220f;
      }
    }
  }

  [StructLayout(LayoutKind.Auto)]
  internal struct BoidIntegrateManualSystem : ISystem, ISchedulable<BoidIntegrateManualSystem> {
    public static IScheduledSystem Schedule(World world, in BoidIntegrateManualSystem system)
      => new PreparedIntegrateSystem(world);

    public static void DeclareOrder(ScheduleOrder order)
      => order.After<BoidFlockingManualSystem>();

    public static void DeclareAccess(ScheduleAccess access)
      => access.Write<BoidMotion>().ReadResource<BoidsStepState>();

    private sealed class PreparedIntegrateSystem : IScheduledSystem {
      private readonly PreparedQuery _allMotions;
      private readonly World _world;

      internal PreparedIntegrateSystem(World world) {
        _world = world;
        _allMotions = world.Query().Write<BoidMotion>().Prepare();
      }

      public void Run(CommandBuffer commands) {
        _ = commands;
        BoidsStepState state;
        using (var read = _world.Read()) {
          state = read.Resource<BoidsStepState>();
        }

        using var write = _allMotions.Write();
        foreach (var chunk in write) {
          if (chunk.Has<FoodTag>()) {
            continue;
          }

          var motions = chunk.Write<BoidMotion>();
          var isPredator = chunk.Has<PredatorTag>();
          for (var i = 0; i < motions.Length; i++) {
            ref var m = ref motions[i];
            if (isPredator) {
              ClampSpeed(ref m.Vx, ref m.Vy, 80f, 145f);
            }

            m.X += m.Vx * state.Dt;
            m.Y += m.Vy * state.Dt;

            if (m.X < 18f) {
              m.X = 18f;
              m.Vx = MathF.Abs(m.Vx);
            }
            else if (m.X > state.Width - 18f) {
              m.X = state.Width - 18f;
              m.Vx = -MathF.Abs(m.Vx);
            }

            if (m.Y < 18f) {
              m.Y = 18f;
              m.Vy = MathF.Abs(m.Vy);
            }
            else if (m.Y > state.Height - 18f) {
              m.Y = state.Height - 18f;
              m.Vy = -MathF.Abs(m.Vy);
            }
          }
        }
      }
    }
  }
}
