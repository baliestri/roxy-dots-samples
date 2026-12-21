// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using Roxy.Entities.Collections;
using Roxy.Examples.Games.Core;

namespace Roxy.Examples.Games.Games.SwarmSurvival;

internal static class SwarmJobs {
  internal const int GRID_COLS = 16;
  internal const int GRID_ROWS = 9;
  private const float CELL_SIZE = 60f;

  private static int GetCellIndex(float x, float y) {
    var cx = Math.Clamp((int)(x / CELL_SIZE), 0, GRID_COLS - 1);
    var cy = Math.Clamp((int)(y / CELL_SIZE), 0, GRID_ROWS - 1);
    return cy * GRID_COLS + cx;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct EnemySnapshot {
    public Entity Entity;
    public float X;
    public float Y;
    public float Speed;
    public float Radius;
    public int NextInCell;
    public float SteerVx;
    public float SteerVy;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct ProjectileSnapshot {
    public Entity Entity;
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public int Damage;
    public int HitEnemyIndex;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct HitResult {
    public int DamageEvents;
  }

  [StructLayout(LayoutKind.Auto)]
  internal readonly struct BuildSpatialGridJob(NativeArray<int> cellHeads, NativeList<EnemySnapshot> enemies) : IJob {
    public void Execute() {
      var heads = cellHeads.AsSpan();
      heads.Fill(-1);

      var span = enemies.AsSpan();
      for (var i = 0; i < span.Length; i++) {
        var cell = GetCellIndex(span[i].X, span[i].Y);
        span[i].NextInCell = heads[cell];
        heads[cell] = i;
      }
    }
  }

  [StructLayout(LayoutKind.Auto)]
  internal readonly struct EnemySteerBatchJob(
    NativeArray<int> cellHeads,
    NativeList<EnemySnapshot> enemies,
    float playerX,
    float playerY) : IJobParallelForBatch {
    public void Execute(int startIndex, int count) {
      var heads = cellHeads.AsReadOnlySpan();
      var span = enemies.AsSpan();
      var end = startIndex + count;

      for (var i = startIndex; i < end; i++) {
        ref var self = ref span[i];
        var dx = playerX - self.X;
        var dy = playerY - self.Y;
        var distSq = dx * dx + dy * dy;
        var invDist = distSq > 1e-4f ? 1f / MathF.Sqrt(distSq) : 0f;
        var vx = dx * invDist * self.Speed;
        var vy = dy * invDist * self.Speed;

        ApplyNeighborSeparation(heads, span, i, self.X, self.Y, self.Radius, ref vx, ref vy);
        self.SteerVx = vx;
        self.SteerVy = vy;
      }
    }

    private static void ApplyNeighborSeparation(ReadOnlySpan<int> heads, Span<EnemySnapshot> span, int selfIndex,
      float x, float y, float radius, ref float vx, ref float vy) {
      var cx = Math.Clamp((int)(x / CELL_SIZE), 0, GRID_COLS - 1);
      var cy = Math.Clamp((int)(y / CELL_SIZE), 0, GRID_ROWS - 1);
      var minDist = radius * 2.1f * (radius * 2.1f);

      for (var oy = -1; oy <= 1; oy++) {
        var ny = cy + oy;
        if (ny is < 0 or >= GRID_ROWS) {
          continue;
        }

        for (var ox = -1; ox <= 1; ox++) {
          var nx = cx + ox;
          if (nx is < 0 or >= GRID_COLS) {
            continue;
          }

          var other = heads[ny * GRID_COLS + nx];
          var visited = 0;
          while (other >= 0 &&
                 visited < 8) {
            visited++;
            if (other != selfIndex) {
              var sdx = x - span[other].X;
              var sdy = y - span[other].Y;
              var d2 = sdx * sdx + sdy * sdy;
              if (d2 > 0.01f &&
                  d2 < minDist) {
                var dist = MathF.Sqrt(d2);
                var push = (1f - dist / (radius * 2.1f)) * 95f;
                vx += sdx / dist * push;
                vy += sdy / dist * push;
              }
            }

            other = span[other].NextInCell;
          }
        }
      }
    }
  }

  [StructLayout(LayoutKind.Auto)]
  internal readonly struct ProjectileCollideJob : IJobParallelFor {
    private readonly NativeArray<int> _cellHeads;
    private readonly NativeList<EnemySnapshot> _enemies;
    private readonly NativeList<ProjectileSnapshot> _projectiles;
    private readonly float _dt;

    internal ProjectileCollideJob(NativeArray<int> cellHeads, NativeList<EnemySnapshot> enemies,
      NativeList<ProjectileSnapshot> projectiles, float dt) {
      _cellHeads = cellHeads;
      _enemies = enemies;
      _projectiles = projectiles;
      _dt = dt;
    }

    public void Execute(int index) {
      var heads = _cellHeads.AsReadOnlySpan();
      var enemySpan = _enemies.AsReadOnlySpan();
      ref var proj = ref _projectiles[index];

      proj.X += proj.Vx * _dt;
      proj.Y += proj.Vy * _dt;
      proj.HitEnemyIndex = -1;

      if (proj.X < -20f ||
          proj.X > RenderBuffer.LOGICAL_WIDTH + 20f ||
          proj.Y < -20f ||
          proj.Y > RenderBuffer.LOGICAL_HEIGHT + 20f) {
        return;
      }

      var cx = Math.Clamp((int)(proj.X / CELL_SIZE), 0, GRID_COLS - 1);
      var cy = Math.Clamp((int)(proj.Y / CELL_SIZE), 0, GRID_ROWS - 1);
      for (var oy = -1; oy <= 1; oy++) {
        var ny = cy + oy;
        if (ny is < 0 or >= GRID_ROWS) {
          continue;
        }

        for (var ox = -1; ox <= 1; ox++) {
          var nx = cx + ox;
          if (nx is < 0 or >= GRID_COLS) {
            continue;
          }

          var enemyIdx = heads[ny * GRID_COLS + nx];
          while (enemyIdx >= 0) {
            var enemy = enemySpan[enemyIdx];
            var dx = proj.X - enemy.X;
            var dy = proj.Y - enemy.Y;
            var hitR = enemy.Radius + 5f;
            if (dx * dx + dy * dy <= hitR * hitR) {
              proj.HitEnemyIndex = enemyIdx;
              return;
            }

            enemyIdx = enemy.NextInCell;
          }
        }
      }
    }
  }

  [StructLayout(LayoutKind.Auto)]
  internal readonly struct CollectHitSummaryJob(
    NativeList<ProjectileSnapshot> projectiles,
    NativeArray<HitResult> summary)
    : IJobFor {
    public void Execute(int index) {
      if (projectiles[index].HitEnemyIndex >= 0) {
        summary[0].DamageEvents++;
      }
    }
  }
}
