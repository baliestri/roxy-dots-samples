// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.CompilerServices;
using Roxy.Entities.Collections;
using Roxy.Entities.Memory;
using Roxy.Examples.Games.Core;
using static Roxy.Examples.Games.Games.SwarmSurvival.SwarmComponents;
using static Roxy.Examples.Games.Games.SwarmSurvival.SwarmJobs;
using static Roxy.Examples.Games.Games.SwarmSurvival.SwarmSystems;

namespace Roxy.Examples.Games.Games.SwarmSurvival;

public sealed class SwarmSurvivalGame : IMiniGame {
  private readonly static GameMetadata _metadata = new() {
    Id = "swarm",
    Title = "Swarm Survival",
    Genre = "Bullet Heaven",
    Summary =
      "Spatial-grid hordes backed by ArenaAllocator, chained Jobs (IJob, IJobParallelForBatch, IJobParallelFor, IJobFor), [Parallel] systems, and OptionalRead/OptionalWrite.",
    ControlsHint = "WASD / Arrow keys or click+drag to steer the orbital core. Auto-fires; collect XP gems.",
    FeatureBadges = [
      "ArenaAllocator", "NativeArray<T>", "NativeList<T>", "IJob", "IJobFor", "IJobParallelFor", "IJobParallelForBatch",
      "JobHandle.CombineDependencies", "Dispose(JobHandle)", "[Parallel]", "OptionalRead<T>", "OptionalWrite<T>",
      "DeferredEntity"
    ],
    Actions = [
      new GameActionDescriptor(GameAction.SpawnWave, "Spawn Wave")
    ]
  };

  private readonly CommandBuffer _commands;
  private readonly PreparedQuery _enemyQuery;
  private readonly ArenaAllocator _frameArena;
  private readonly PreparedQuery _orbQuery;
  private readonly PreparedQuery _particleQuery;
  private readonly PreparedQuery _projectileQuery;

  private readonly WorkerPool _workers;
  private readonly World _world;
  private bool _disposed;
  private int _lastPendingCommands;
  private Entity _player;
  private float _playerX = RenderBuffer.LOGICAL_WIDTH * 0.5f;
  private float _playerY = RenderBuffer.LOGICAL_HEIGHT * 0.5f;
  private long _totalCommandsApplied;

  public SwarmSurvivalGame(WorkerPool workers) {
    ArgumentNullException.ThrowIfNull(workers);
    _workers = workers;
    var runtime = new RuntimeBuilder()
      .AddModule<GamesModule>()
      .RegisterResource<SwarmState>("swarm-state")
      .UseWorkers(workers)
      .Build();
    _world = runtime.CreateWorld();
    _frameArena = new ArenaAllocator();
    _commands = _world.CreateCommandBuffer();

    _enemyQuery = _world.Query().All<SwarmEnemyTag>().Read<SwarmPosition>().Read<SwarmEnemyBody>().Prepare();
    _projectileQuery = _world.Query().All<SwarmProjectileTag>().Read<SwarmPosition>().Read<SwarmVelocity>()
      .Read<SwarmProjectile>().Prepare();
    _orbQuery = _world.Query().All<SwarmOrbTag>().Read<SwarmPosition>().Read<SwarmXpOrb>().Prepare();
    _particleQuery = _world.Query().All<SwarmParticleTag>().Read<SwarmPosition>().Read<SwarmParticle>().Prepare();

    InitializeSession();
  }

  public GameMetadata Metadata => _metadata;

  public void Step(in InputFrame input, float deltaTime) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (deltaTime <= 0f) {
      return;
    }

    var state = ReadState();
    if (state.Hp <= 0) {
      return;
    }

    MovePlayer(in input, deltaTime);
    UpdateWaveAndAutoFire(ref state, deltaTime);
    RunSpatialJobPipeline(ref state, deltaTime);
    CollectXpOrbs(ref state);

    _world.SetResource(in state);

    ParticleDecaySystem.Prepare(_world).Run(new ParticleDecaySystem(deltaTime), _commands);
    BurnDotSystem.Prepare(_world).Run(new BurnDotSystem(deltaTime, state.RngState), _commands);
    OrbMagnetSystem.Prepare(_world).Run(new OrbMagnetSystem(_playerX, _playerY, deltaTime));

    PlaybackFrameCommands();
  }

  public void TriggerAction(GameAction action, int argument = 0) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    _ = argument;
    if (action != GameAction.SpawnWave) {
      return;
    }

    var state = ReadState();
    SpawnEnemyRing(ref state, 18);
    state.Wave++;
    _world.SetResource(in state);
    PlaybackFrameCommands();
  }

  public void Render(RenderBuffer buffer) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    DrawArenaBackdrop(buffer);
    DrawParticles(buffer);
    DrawOrbs(buffer);
    DrawEnemies(buffer);
    DrawProjectiles(buffer);
    DrawPlayer(buffer);
  }

  public GameMetrics GetMetrics() {
    var stats = _world.GetStatistics();
    var state = ReadState();
    return new GameMetrics {
      EntityCount = (int)stats.EntityCount,
      ArchetypeCount = stats.ArchetypeCount,
      ChunkCount = stats.ChunkCount,
      NativeAllocatedBytes = _frameArena.ReservedBytes,
      CommandsPending = _lastPendingCommands,
      TotalCommandsApplied = _totalCommandsApplied,
      Score = state.Kills,
      Status = state.Hp > 0 ? "Playing" : "Lost",
      Detail = $"Wave {state.Wave} | Lv {state.Level} ({state.Xp}/{state.NextLevelXp} XP) | HP {state.Hp}/{state.MaxHp}"
    };
  }

  public void Dispose() {
    if (_disposed) {
      return;
    }

    _disposed = true;
    _commands.Dispose();
    _frameArena.Dispose();
    _world.Dispose();
  }

  private SwarmState ReadState() {
    using var read = _world.Read();
    return read.Resource<SwarmState>();
  }

  private void InitializeSession() {
    _playerX = RenderBuffer.LOGICAL_WIDTH * 0.5f;
    _playerY = RenderBuffer.LOGICAL_HEIGHT * 0.5f;

    var state = new SwarmState {
      Wave = 1,
      Level = 1,
      Xp = 0,
      NextLevelXp = 10,
      Hp = 100,
      MaxHp = 100,
      Kills = 0,
      FireCooldown = 0.05f,
      WaveTimer = 0.1f,
      HitCooldown = 0f,
      RngState = 0x13572468u
    };

    _player = _world.Create();
    _world.Add<SwarmPlayerTag>(_player);
    _world.Add(_player, new SwarmPosition(_playerX, _playerY));
    SpawnEnemyRing(ref state, 14);
    _world.SetResource(in state);
    PlaybackFrameCommands();
  }

  private void MovePlayer(in InputFrame input, float dt) {
    var vx = input.MoveX;
    var vy = input.MoveY;
    if (input.PointerDown &&
        MathF.Abs(vx) < 0.01f &&
        MathF.Abs(vy) < 0.01f) {
      var pdx = input.PointerX - _playerX;
      var pdy = input.PointerY - _playerY;
      var distSq = pdx * pdx + pdy * pdy;
      if (distSq > 16f) {
        var inv = 1f / MathF.Sqrt(distSq);
        vx = pdx * inv;
        vy = pdy * inv;
      }
    }

    var lenSq = vx * vx + vy * vy;
    if (lenSq > 1f) {
      var inv = 1f / MathF.Sqrt(lenSq);
      vx *= inv;
      vy *= inv;
    }

    _playerX = Math.Clamp(_playerX + vx * 185f * dt, 24f, RenderBuffer.LOGICAL_WIDTH - 24f);
    _playerY = Math.Clamp(_playerY + vy * 185f * dt, 24f, RenderBuffer.LOGICAL_HEIGHT - 24f);

    using var write = _world.Write();
    write.Set(_player, new SwarmPosition(_playerX, _playerY));
  }

  private void UpdateWaveAndAutoFire(ref SwarmState state, float dt) {
    state.HitCooldown = MathF.Max(0f, state.HitCooldown - dt);
    state.WaveTimer -= dt;
    if (state.WaveTimer <= 0f) {
      SpawnEnemyRing(ref state, 8 + state.Wave * 3);
      state.Wave++;
      state.WaveTimer = MathF.Max(2.6f, 5.2f - state.Wave * 0.15f);
    }

    state.FireCooldown -= dt;
    if (state.FireCooldown > 0f) {
      return;
    }

    var burst = 1 + Math.Min(5, state.Level / 2);
    state.FireCooldown = MathF.Max(0.14f, 0.42f - state.Level * 0.03f);
    FireNearestBurst(ref state, burst);
  }

  private void FireNearestBurst(ref SwarmState state, int burst) {
    var bestX = _playerX + 100f;
    var bestY = _playerY;
    var bestDistSq = float.MaxValue;

    using (var query = _enemyQuery.Read()) {
      foreach (var chunk in query) {
        var posCol = chunk.Read<SwarmPosition>();
        for (var i = 0; i < posCol.Length; i++) {
          var dx = posCol[i].X - _playerX;
          var dy = posCol[i].Y - _playerY;
          var d2 = dx * dx + dy * dy;
          if (d2 < bestDistSq) {
            bestDistSq = d2;
            bestX = posCol[i].X;
            bestY = posCol[i].Y;
          }
        }
      }
    }

    var baseAngle = MathF.Atan2(bestY - _playerY, bestX - _playerX);
    for (var i = 0; i < burst; i++) {
      var spread = (i - (burst - 1) * 0.5f) * 0.18f;
      var angle = baseAngle + spread;
      var shot = _commands.Create();
      _commands.Add<SwarmProjectileTag>(shot);
      _commands.Add(shot, new SwarmPosition(_playerX, _playerY));
      _commands.Add(shot, new SwarmVelocity(MathF.Cos(angle) * 440f, MathF.Sin(angle) * 440f));
      _commands.Add(shot, new SwarmProjectile(1.5f, 12 + state.Level * 3, 1));
    }

    _ = NextRandom(ref state.RngState);
  }

  private void RunSpatialJobPipeline(ref SwarmState state, float dt) {
    _frameArena.Reset();
    var cellHeads = new NativeArray<int>(GRID_COLS * GRID_ROWS, _frameArena);
    var enemySnapshots = new NativeList<EnemySnapshot>(128, _frameArena);
    var projectileSnapshots = new NativeList<ProjectileSnapshot>(64, _frameArena);
    var hitSummary = new NativeArray<HitResult>(1, _frameArena);

    SnapshotEnemiesAndProjectiles(ref enemySnapshots, ref projectileSnapshots);

    var buildHandle = new BuildSpatialGridJob(cellHeads, enemySnapshots).Schedule(_workers);
    var steerHandle = new EnemySteerBatchJob(cellHeads, enemySnapshots, _playerX, _playerY)
      .Schedule(_workers, enemySnapshots.Length, 24, buildHandle);
    var projHandle = new ProjectileCollideJob(cellHeads, enemySnapshots, projectileSnapshots, dt)
      .Schedule(_workers, projectileSnapshots.Length, 16, buildHandle);
    var combined = JobHandle.CombineDependencies(steerHandle, projHandle);
    var summaryHandle =
      new CollectHitSummaryJob(projectileSnapshots, hitSummary).Schedule(_workers, projectileSnapshots.Length,
        combined);

    summaryHandle.Complete();
    ApplyJobResults(ref state, enemySnapshots.AsReadOnlySpan(), projectileSnapshots.AsReadOnlySpan(), dt);

    cellHeads.Dispose(summaryHandle);
    enemySnapshots.Dispose(summaryHandle);
    projectileSnapshots.Dispose(summaryHandle);
    hitSummary.Dispose(summaryHandle);
  }

  private void SnapshotEnemiesAndProjectiles(ref NativeList<EnemySnapshot> enemySnapshots,
    ref NativeList<ProjectileSnapshot> projectileSnapshots) {
    using (var read = _enemyQuery.Read()) {
      foreach (var chunk in read) {
        var entities = chunk.Entities;
        var pos = chunk.Read<SwarmPosition>();
        var body = chunk.Read<SwarmEnemyBody>();
        for (var i = 0; i < entities.Length; i++)
          enemySnapshots.Add(new EnemySnapshot {
            Entity = entities[i],
            X = pos[i].X,
            Y = pos[i].Y,
            Speed = body[i].Speed,
            Radius = body[i].Radius,
            NextInCell = -1
          });
      }
    }

    using var projRead = _projectileQuery.Read();
    foreach (var chunk in projRead) {
      var entities = chunk.Entities;
      var pos = chunk.Read<SwarmPosition>();
      var vel = chunk.Read<SwarmVelocity>();
      var proj = chunk.Read<SwarmProjectile>();
      for (var i = 0; i < entities.Length; i++)
        projectileSnapshots.Add(new ProjectileSnapshot {
          Entity = entities[i],
          X = pos[i].X,
          Y = pos[i].Y,
          Vx = vel[i].Vx,
          Vy = vel[i].Vy,
          Damage = proj[i].Damage,
          HitEnemyIndex = -1
        });
    }
  }

  private void ApplyJobResults(ref SwarmState state, ReadOnlySpan<EnemySnapshot> enemySnapshots,
    ReadOnlySpan<ProjectileSnapshot> projectileSnapshots, float dt) {
    using var write = _world.Write();
    foreach (var snap in enemySnapshots) {
      var nx = Math.Clamp(snap.X + snap.SteerVx * dt, 12f, RenderBuffer.LOGICAL_WIDTH - 12f);
      var ny = Math.Clamp(snap.Y + snap.SteerVy * dt, 12f, RenderBuffer.LOGICAL_HEIGHT - 12f);
      write.Set(snap.Entity, new SwarmPosition(nx, ny));

      var pdx = nx - _playerX;
      var pdy = ny - _playerY;
      var hitDist = snap.Radius + 13f;
      if (state.HitCooldown <= 0f &&
          pdx * pdx + pdy * pdy <= hitDist * hitDist) {
        state.Hp = Math.Max(0, state.Hp - 8);
        state.HitCooldown = 0.35f;
      }
    }

    foreach (var proj in projectileSnapshots) ApplyProjectileOutcome(ref state, write, in proj, enemySnapshots, dt);
  }

  private void ApplyProjectileOutcome(ref SwarmState state, WriteScope write, in ProjectileSnapshot proj,
    ReadOnlySpan<EnemySnapshot> enemySnapshots, float dt) {
    var life = write.Get<SwarmProjectile>(proj.Entity);
    life.LifeSeconds -= dt;

    if (proj.HitEnemyIndex >= 0) {
      var target = enemySnapshots[proj.HitEnemyIndex].Entity;
      var armor = write.Has<SwarmArmor>(target)
        ? new OptionalRead<SwarmArmor>(ref Unsafe.AsRef(in write.Get<SwarmArmor>(target)))
        : default;
      var body = write.Get<SwarmEnemyBody>(target);
      var dmg = (int)ApplyArmorScale(armor, proj.Damage);
      body.Hp -= dmg;
      write.Set(target, in body);

      if (!write.Has<SwarmBurn>(target)) {
        _commands.Add(target, new SwarmBurn(2.2f, 0f));
      }

      SpawnHitBurst(proj.X, proj.Y, RenderCommand.Color(255, 200, 90), 3);

      if (body.Hp <= 0) {
        state.Kills++;
        var orb = _commands.Create();
        _commands.Add<SwarmOrbTag>(orb);
        _commands.Add(orb,
          new SwarmPosition(enemySnapshots[proj.HitEnemyIndex].X, enemySnapshots[proj.HitEnemyIndex].Y));
        _commands.Add(orb, new SwarmXpOrb(2));
        _commands.Destroy(target);
      }

      _commands.Destroy(proj.Entity);
      return;
    }

    if (life.LifeSeconds <= 0f ||
        proj.X < -20f ||
        proj.X > RenderBuffer.LOGICAL_WIDTH + 20f ||
        proj.Y < -20f ||
        proj.Y > RenderBuffer.LOGICAL_HEIGHT + 20f) {
      _commands.Destroy(proj.Entity);
      return;
    }

    write.Set(proj.Entity, new SwarmPosition(proj.X, proj.Y));
    write.Set(proj.Entity, in life);
  }

  private void CollectXpOrbs(ref SwarmState state) {
    using var read = _orbQuery.Read();
    foreach (var chunk in read) {
      var entities = chunk.Entities;
      var pos = chunk.Read<SwarmPosition>();
      var orbs = chunk.Read<SwarmXpOrb>();
      for (var i = 0; i < entities.Length; i++) {
        var dx = pos[i].X - _playerX;
        var dy = pos[i].Y - _playerY;
        if (dx * dx + dy * dy > 22f * 22f) {
          continue;
        }

        state.Xp += orbs[i].Value;
        while (state.Xp >= state.NextLevelXp) {
          state.Xp -= state.NextLevelXp;
          state.Level++;
          state.NextLevelXp += 8;
          state.Hp = Math.Min(state.MaxHp, state.Hp + 10);
        }

        _commands.Destroy(entities[i]);
      }
    }
  }

  private void SpawnEnemyRing(ref SwarmState state, int count) {
    for (var i = 0; i < count; i++) {
      var angle = NextRandomFloat(ref state.RngState) * MathF.Tau;
      var rx = RenderBuffer.LOGICAL_WIDTH * 0.5f + MathF.Cos(angle) * 440f;
      var ry = RenderBuffer.LOGICAL_HEIGHT * 0.5f + MathF.Sin(angle) * 250f;
      rx = Math.Clamp(rx, 16f, RenderBuffer.LOGICAL_WIDTH - 16f);
      ry = Math.Clamp(ry, 16f, RenderBuffer.LOGICAL_HEIGHT - 16f);

      var armored = i % 4 == 0;
      var hp = (armored ? 28 : 14) + state.Wave * 4;
      var speed = (armored ? 44f : 62f) + Math.Min(40f, state.Wave * 2f);
      var enemy = _commands.Create();
      _commands.Add<SwarmEnemyTag>(enemy);
      _commands.Add(enemy, new SwarmPosition(rx, ry));
      _commands.Add(enemy, new SwarmEnemyBody(speed, armored ? 12f : 9f, hp, hp));
      if (armored) {
        _commands.Add(enemy, new SwarmArmor(0.35f));
      }
    }
  }

  private void SpawnHitBurst(float x, float y, uint color, int count) {
    for (var i = 0; i < count; i++) {
      var angle = i * (MathF.Tau / count);
      var p = _commands.Create();
      _commands.Add<SwarmParticleTag>(p);
      _commands.Add(p, new SwarmPosition(x, y));
      _commands.Add(p, new SwarmVelocity(MathF.Cos(angle) * 90f, MathF.Sin(angle) * 90f));
      _commands.Add(p, new SwarmParticle(0.28f, 0.28f, color));
    }
  }

  private void PlaybackFrameCommands() {
    _lastPendingCommands = _commands.GetStatistics().Count;
    if (_lastPendingCommands == 0) {
      _commands.Reset();
      return;
    }

    var result = _commands.Playback();
    _totalCommandsApplied += result.AppliedCount;
    _commands.Reset();
  }

  private static void DrawArenaBackdrop(RenderBuffer buffer) {
    buffer.AddFilledRect(0f, 0f, RenderBuffer.LOGICAL_WIDTH, RenderBuffer.LOGICAL_HEIGHT,
      RenderCommand.Color(12, 16, 24));
    for (var x = 60f; x < RenderBuffer.LOGICAL_WIDTH; x += 60f)
      buffer.AddLine(x, 0f, x, RenderBuffer.LOGICAL_HEIGHT, 1f, RenderCommand.Color(24, 34, 48));

    for (var y = 60f; y < RenderBuffer.LOGICAL_HEIGHT; y += 60f)
      buffer.AddLine(0f, y, RenderBuffer.LOGICAL_WIDTH, y, 1f, RenderCommand.Color(24, 34, 48));
  }

  private void DrawParticles(RenderBuffer buffer) {
    using var read = _particleQuery.Read();
    foreach (var chunk in read) {
      var pos = chunk.Read<SwarmPosition>();
      var particles = chunk.Read<SwarmParticle>();
      for (var i = 0; i < pos.Length; i++) {
        var r = 2f + 3f * Math.Clamp(particles[i].Life / particles[i].MaxLife, 0f, 1f);
        buffer.AddFilledCircle(pos[i].X, pos[i].Y, r, particles[i].Rgba);
      }
    }
  }

  private void DrawOrbs(RenderBuffer buffer) {
    using var read = _orbQuery.Read();
    foreach (var chunk in read) {
      var pos = chunk.Read<SwarmPosition>();
      var orb = chunk.Read<SwarmXpOrb>();
      for (var i = 0; i < pos.Length; i++) {
        var color = orb[i].Value > 1 ? RenderCommand.Color(72, 245, 195) : RenderCommand.Color(56, 189, 248);
        buffer.AddFilledCircle(pos[i].X, pos[i].Y, 4.5f, color);
      }
    }
  }

  private void DrawEnemies(RenderBuffer buffer) {
    using var read = _enemyQuery.Read();
    foreach (var chunk in read) {
      var pos = chunk.Read<SwarmPosition>();
      var body = chunk.Read<SwarmEnemyBody>();
      var armored = chunk.Has<SwarmArmor>();
      var burning = chunk.Has<SwarmBurn>();
      var fill = burning
        ? RenderCommand.Color(251, 146, 60)
        : armored
          ? RenderCommand.Color(168, 85, 247)
          : RenderCommand.Color(244, 63, 94);
      for (var i = 0; i < pos.Length; i++) {
        buffer.AddFilledCircle(pos[i].X, pos[i].Y, body[i].Radius, fill);
        if (armored) {
          buffer.AddCircle(pos[i].X, pos[i].Y, body[i].Radius + 2f, 1.5f, RenderCommand.Color(226, 232, 240));
        }
      }
    }
  }

  private void DrawProjectiles(RenderBuffer buffer) {
    using var read = _projectileQuery.Read();
    foreach (var chunk in read) {
      var pos = chunk.Read<SwarmPosition>();
      for (var i = 0; i < pos.Length; i++)
        buffer.AddFilledCircle(pos[i].X, pos[i].Y, 4f, RenderCommand.Color(250, 204, 21));
    }
  }

  private void DrawPlayer(RenderBuffer buffer) {
    var state = ReadState();
    var hpRatio = state.MaxHp > 0 ? Math.Clamp((float)state.Hp / state.MaxHp, 0f, 1f) : 0f;
    buffer.AddFilledCircle(_playerX, _playerY, 13f, RenderCommand.Color(34, 211, 238));
    buffer.AddRing(_playerX, _playerY, 20f, 3f, RenderCommand.Color(16, 185, 129), hpRatio);
  }

  private static uint NextRandom(ref uint state) {
    state ^= state << 13;
    state ^= state >> 17;
    state ^= state << 5;
    return state;
  }

  private static float NextRandomFloat(ref uint state)
    => (NextRandom(ref state) & 0x00FF_FFFFu) / (float)0x0100_0000u;
}
