// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Examples.Games.Core;
using static Roxy.Examples.Games.Games.VectorAsteroids.AsteroidsComponents;
using static Roxy.Examples.Games.Games.VectorAsteroids.AsteroidsExternalTags;
using static Roxy.Examples.Games.Games.VectorAsteroids.AsteroidsSystems;

namespace Roxy.Examples.Games.Games.VectorAsteroids;

public sealed class VectorAsteroidsGame : IMiniGame {
  private readonly static GameMetadata _metadata = new() {
    Id = "asteroids",
    Title = "Vector Asteroids",
    Genre = "Arcade Space Shooter",
    Summary =
      "Combines [WithAll], [WithAny], and [WithNone] filters, [Registers<T>] registration, [Input] stepping, IEnableableComponent shield/thruster toggles, and CommandBufferStatistics.",
    ControlsHint = "A/D rotates, W thrusts, Space/click fires, Shift activates the energy shield.",
    FeatureBadges = [
      "[WithAny<T>]", "[WithNone<T>]", "[WithAll<T>]", "[Registers<T>]", "[Input]",
      "IEnableableComponent", "CommandBuffer", "DeferredEntity", "CommandBufferStatistics", "PlaybackResult"
    ],
    Actions = [
      new GameActionDescriptor(GameAction.SpawnWave, "Spawn Wave")
    ]
  };

  private readonly PreparedQuery _asteroidQuery;
  private readonly PreparedQuery _bulletQuery;
  private readonly PreparedQuery _bulletRenderQuery;
  private readonly CommandBuffer _commands;
  private readonly PreparedQuery _saucerQuery;
  private readonly PreparedQuery _shipRenderQuery;
  private readonly World _world;
  private bool _disposed;
  private float _fireCooldown;
  private int _lastPendingCommands;
  private int _lives = 3;
  private uint _rng = 0x9E3779B9u;
  private float _saucerTimer = 6f;
  private int _score;
  private Entity _ship;
  private long _totalCommandsApplied;
  private int _wave = 1;

  public VectorAsteroidsGame(WorkerPool workers) {
    ArgumentNullException.ThrowIfNull(workers);
    var runtime = new RuntimeBuilder()
      .AddModule<GamesModule>()
      .RegisterResource<AsteroidHazardProbe>("asteroid-probe")
      .UseWorkers(workers)
      .Build();

    _world = runtime.CreateWorld();
    _commands = _world.CreateCommandBuffer();

    _asteroidQuery = _world.Query().All<ExternalAsteroidTag>().Read<BodyMotion>().Read<AsteroidBody>().Prepare();
    _saucerQuery = _world.Query().All<SaucerTag>().Read<BodyMotion>().Prepare();
    _bulletQuery = _world.Query().All<BulletTag>().Write<BodyMotion>().Write<BulletBody>().Prepare();
    _bulletRenderQuery = _world.Query().All<BulletTag>().Read<BodyMotion>().Prepare();
    _shipRenderQuery = _world.Query().All<ShipTag>().Read<ShipPose>().Read<ShipShield>().Prepare();

    SeedArena();
  }

  public GameMetadata Metadata => _metadata;

  public void Step(in InputFrame input, float deltaTime) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (deltaTime <= 0f ||
        _lives <= 0) {
      return;
    }

    var stepInput = new AsteroidStepInput {
      Turn = input.MoveX,
      Thrust = MathF.Max(0f, -input.MoveY > 0.05f ? -input.MoveY : input.MoveY > 0.05f ? input.MoveY : 0f),
      ShieldRequested = input.ActionSecondary,
      Dt = deltaTime
    };

    ShipControlSystem.Prepare(_world).Run(default, _commands, in stepInput);
    SpaceWrapSystem.Prepare(_world).Run(default, in stepInput);

    _world.SetResource(new AsteroidHazardProbe { VulnerableShips = 0 });
    ShipVulnerabilityProbeSystem.Prepare(_world).Run(default);
    var shipVulnerable = ReadProbe().VulnerableShips > 0;

    UpdateFiring(in input, deltaTime);
    UpdateBulletsAndCollisions(deltaTime);
    CheckShipCollision(shipVulnerable);
    UpdateWaveAndSaucer(deltaTime);

    PlaybackFrameCommands();
  }

  public void TriggerAction(GameAction action, int argument = 0) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    _ = argument;
    if (action != GameAction.SpawnWave) {
      return;
    }

    _wave++;
    SpawnAsteroids(5 + _wave);
    PlaybackFrameCommands();
  }

  public void Render(RenderBuffer buffer) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    buffer.AddFilledRect(0f, 0f, RenderBuffer.LOGICAL_WIDTH, RenderBuffer.LOGICAL_HEIGHT,
      RenderCommand.Color(8, 11, 18));
    DrawAsteroids(buffer);
    DrawSaucers(buffer);
    DrawBullets(buffer);
    DrawShip(buffer);
  }

  public GameMetrics GetMetrics() {
    var stats = _world.GetStatistics();
    return new GameMetrics {
      EntityCount = (int)stats.EntityCount,
      ArchetypeCount = stats.ArchetypeCount,
      ChunkCount = stats.ChunkCount,
      CommandsPending = _lastPendingCommands,
      TotalCommandsApplied = _totalCommandsApplied,
      Score = _score,
      Status = _lives > 0 ? "Playing" : "Lost",
      Detail = $"Wave {_wave} | Lives {_lives} | Cmds applied {_totalCommandsApplied}"
    };
  }

  public void Dispose() {
    if (_disposed) {
      return;
    }

    _disposed = true;
    _commands.Dispose();
    _world.Dispose();
  }

  private AsteroidHazardProbe ReadProbe() {
    using var read = _world.Read();
    return read.Resource<AsteroidHazardProbe>();
  }

  private void SeedArena() {
    _ship = _world.Create();
    _world.Add<ShipTag>(_ship);
    _world.Add(_ship,
      new ShipPose(RenderBuffer.LOGICAL_WIDTH * 0.5f, RenderBuffer.LOGICAL_HEIGHT * 0.5f, 0f, 0f, -MathF.PI * 0.5f));
    _world.Add(_ship, new ShipShield(1.5f, 1.5f, 1.5f));
    _world.Add<ShieldActive>(_ship);
    _world.Add<ThrusterActive>(_ship);

    using (var write = _world.Write()) {
      write.SetEnabled<ShieldActive>(_ship, false);
      write.SetEnabled<ThrusterActive>(_ship, false);
    }

    SpawnAsteroids(6);
    PlaybackFrameCommands();
  }

  private void UpdateFiring(in InputFrame input, float dt) {
    _fireCooldown = MathF.Max(0f, _fireCooldown - dt);
    if (input is { ActionPrimary: false, PointerJustPressed: false, PointerDown: false } ||
        _fireCooldown > 0f) {
      return;
    }

    ShipPose pose;
    using (var read = _world.Read()) {
      pose = read.Get<ShipPose>(_ship);
    }

    _fireCooldown = 0.16f;
    var bullet = _commands.Create();
    _commands.Add<BulletTag>(bullet);
    _commands.Add(bullet,
      new BodyMotion(pose.X + MathF.Cos(pose.Angle) * 16f, pose.Y + MathF.Sin(pose.Angle) * 16f,
        MathF.Cos(pose.Angle) * 480f, MathF.Sin(pose.Angle) * 480f, 3f));
    _commands.Add(bullet, new BulletBody(1.1f));
  }

  private void UpdateBulletsAndCollisions(float dt) {
    Span<(Entity Entity, float X, float Y)> activeBullets = stackalloc (Entity, float, float)[64];
    var bulletCount = AdvanceBullets(dt, activeBullets);
    if (bulletCount == 0) {
      return;
    }

    Span<bool> consumed = stackalloc bool[bulletCount];
    CollideBulletsWithAsteroids(activeBullets[..bulletCount], consumed);
    CollideBulletsWithSaucers(activeBullets[..bulletCount], consumed);
  }

  private int AdvanceBullets(float dt, Span<(Entity Entity, float X, float Y)> activeBullets) {
    var bulletCount = 0;
    using var write = _bulletQuery.Write();
    foreach (var chunk in write) {
      var entities = chunk.Entities;
      var motions = chunk.Write<BodyMotion>();
      var bullets = chunk.Write<BulletBody>();
      for (var i = 0; i < entities.Length; i++) {
        ref var m = ref motions[i];
        ref var b = ref bullets[i];
        m.X = WrapCoord(m.X + m.Vx * dt, RenderBuffer.LOGICAL_WIDTH);
        m.Y = WrapCoord(m.Y + m.Vy * dt, RenderBuffer.LOGICAL_HEIGHT);
        b.Life -= dt;
        if (b.Life <= 0f) {
          _commands.Destroy(entities[i]);
        }
        else if (bulletCount < activeBullets.Length) {
          activeBullets[bulletCount++] = (entities[i], m.X, m.Y);
        }
      }
    }

    return bulletCount;
  }

  private void CollideBulletsWithAsteroids(ReadOnlySpan<(Entity Entity, float X, float Y)> activeBullets,
    Span<bool> consumed) {
    using var astRead = _asteroidQuery.Read();
    foreach (var chunk in astRead) {
      var entities = chunk.Entities;
      var motions = chunk.Read<BodyMotion>();
      var bodies = chunk.Read<AsteroidBody>();
      for (var a = 0; a < entities.Length; a++) {
        var m = motions[a];
        for (var b = 0; b < activeBullets.Length; b++) {
          if (consumed[b]) {
            continue;
          }

          var dx = m.X - activeBullets[b].X;
          var dy = m.Y - activeBullets[b].Y;
          if (dx * dx + dy * dy > (m.Radius + 4f) * (m.Radius + 4f)) {
            continue;
          }

          consumed[b] = true;
          _commands.Destroy(activeBullets[b].Entity);
          _commands.Destroy(entities[a]);
          _score += 100 * bodies[a].Tier;
          SplitAsteroid(in m, bodies[a].Tier);
          break;
        }
      }
    }
  }

  private void CollideBulletsWithSaucers(ReadOnlySpan<(Entity Entity, float X, float Y)> activeBullets,
    Span<bool> consumed) {
    using var saucerRead = _saucerQuery.Read();
    foreach (var chunk in saucerRead) {
      var entities = chunk.Entities;
      var motions = chunk.Read<BodyMotion>();
      for (var s = 0; s < entities.Length; s++) {
        var m = motions[s];
        for (var b = 0; b < activeBullets.Length; b++) {
          if (consumed[b]) {
            continue;
          }

          var dx = m.X - activeBullets[b].X;
          var dy = m.Y - activeBullets[b].Y;
          if (dx * dx + dy * dy <= (m.Radius + 4f) * (m.Radius + 4f)) {
            consumed[b] = true;
            _commands.Destroy(activeBullets[b].Entity);
            _commands.Destroy(entities[s]);
            _score += 450;
            break;
          }
        }
      }
    }
  }

  private void SplitAsteroid(in BodyMotion parent, int tier) {
    if (tier <= 1) {
      return;
    }

    var childTier = tier - 1;
    var childRadius = childTier == 2 ? 20f : 11f;
    for (var i = 0; i < 2; i++) {
      var angle = NextRandomFloat() * MathF.Tau;
      var speed = 75f + (childTier == 1 ? 45f : 20f);
      var child = _commands.Create();
      _commands.Add<ExternalAsteroidTag>(child);
      _commands.Add(child,
        new BodyMotion(parent.X, parent.Y, MathF.Cos(angle) * speed, MathF.Sin(angle) * speed, childRadius));
      _commands.Add(child, new AsteroidBody(childTier));
    }
  }

  private void CheckShipCollision(bool shipVulnerable) {
    if (!shipVulnerable) {
      return;
    }

    ShipPose pose;
    ShipShield shield;
    using (var read = _world.Read()) {
      pose = read.Get<ShipPose>(_ship);
      shield = read.Get<ShipShield>(_ship);
    }

    if (shield.InvulnTimer > 0f) {
      return;
    }

    var hit = false;
    using (var astRead = _asteroidQuery.Read()) {
      foreach (var chunk in astRead) {
        var motions = chunk.Read<BodyMotion>();
        for (var i = 0; i < motions.Length; i++) {
          var dx = motions[i].X - pose.X;
          var dy = motions[i].Y - pose.Y;
          var r = motions[i].Radius + 11f;
          if (dx * dx + dy * dy <= r * r) {
            hit = true;
            break;
          }
        }
      }
    }

    if (!hit) {
      return;
    }

    _lives = Math.Max(0, _lives - 1);
    using var write = _world.Write();
    write.Set(_ship,
      new ShipPose(RenderBuffer.LOGICAL_WIDTH * 0.5f, RenderBuffer.LOGICAL_HEIGHT * 0.5f, 0f, 0f, -MathF.PI * 0.5f));
    write.Set(_ship, new ShipShield(shield.MaxEnergy, shield.MaxEnergy, 2.2f));
  }

  private void UpdateWaveAndSaucer(float dt) {
    _saucerTimer -= dt;
    if (_saucerTimer <= 0f) {
      _saucerTimer = 11f;
      var saucer = _commands.Create();
      _commands.Add<SaucerTag>(saucer);
      var fromLeft = (NextRandom() & 1u) == 0u;
      _commands.Add(saucer,
        new BodyMotion(fromLeft ? 10f : RenderBuffer.LOGICAL_WIDTH - 10f, 60f + NextRandomFloat() * 400f,
          fromLeft ? 120f : -120f, 35f, 14f));
    }

    var remaining = 0;
    using (var read = _asteroidQuery.Read()) {
      foreach (var chunk in read) remaining += chunk.Count;
    }

    if (remaining == 0) {
      _wave++;
      SpawnAsteroids(5 + _wave);
    }
  }

  private void SpawnAsteroids(int count) {
    for (var i = 0; i < count; i++) {
      var angle = NextRandomFloat() * MathF.Tau;
      var x = NextRandomFloat() * RenderBuffer.LOGICAL_WIDTH;
      var y = (NextRandom() & 1u) == 0u ? 20f : RenderBuffer.LOGICAL_HEIGHT - 20f;
      var speed = 42f + NextRandomFloat() * 52f;
      var ast = _commands.Create();
      _commands.Add<ExternalAsteroidTag>(ast);
      _commands.Add(ast, new BodyMotion(x, y, MathF.Cos(angle) * speed, MathF.Sin(angle) * speed, 30f));
      _commands.Add(ast, new AsteroidBody(3));
      _commands.Add(ast, new AsteroidWaveSeed<uint>(NextRandom()));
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

  private void DrawAsteroids(RenderBuffer buffer) {
    using var read = _asteroidQuery.Read();
    foreach (var chunk in read) {
      var motions = chunk.Read<BodyMotion>();
      for (var i = 0; i < motions.Length; i++)
        buffer.AddCircle(motions[i].X, motions[i].Y, motions[i].Radius, 2f, RenderCommand.Color(148, 163, 184));
    }
  }

  private void DrawSaucers(RenderBuffer buffer) {
    using var read = _saucerQuery.Read();
    foreach (var chunk in read) {
      foreach (var m in chunk.Read<BodyMotion>()) {
        buffer.AddCircle(m.X, m.Y, m.Radius, 2f, RenderCommand.Color(244, 63, 94));
        buffer.AddLine(m.X - m.Radius, m.Y, m.X + m.Radius, m.Y, 2f, RenderCommand.Color(251, 146, 60));
      }
    }
  }

  private void DrawBullets(RenderBuffer buffer) {
    using var read = _bulletRenderQuery.Read();
    foreach (var chunk in read) {
      foreach (var motion in chunk.Read<BodyMotion>())
        buffer.AddFilledCircle(motion.X, motion.Y, 3f, RenderCommand.Color(56, 189, 248));
    }
  }

  private void DrawShip(RenderBuffer buffer) {
    using var read = _shipRenderQuery.Read();
    foreach (var chunk in read) {
      var entities = chunk.Entities;
      var poses = chunk.Read<ShipPose>();
      var shields = chunk.Read<ShipShield>();
      for (var i = 0; i < entities.Length; i++) {
        var pose = poses[i];
        var shipColor = shields[i].InvulnTimer > 0f
          ? RenderCommand.Color(125, 211, 252)
          : RenderCommand.Color(248, 250, 252);
        buffer.AddTriangle(pose.X, pose.Y, 14f, pose.Angle, 2f, shipColor);

        if (chunk.IsEnabled<ThrusterActive>(i)) {
          var tx = pose.X - MathF.Cos(pose.Angle) * 16f;
          var ty = pose.Y - MathF.Sin(pose.Angle) * 16f;
          buffer.AddFilledCircle(tx, ty, 4f, RenderCommand.Color(251, 146, 60));
        }

        if (chunk.IsEnabled<ShieldActive>(i)) {
          buffer.AddRing(pose.X, pose.Y, 22f, 2.5f, RenderCommand.Color(56, 189, 248),
            shields[i].Energy / shields[i].MaxEnergy);
        }
      }
    }
  }

  private uint NextRandom() {
    _rng ^= _rng << 13;
    _rng ^= _rng >> 17;
    _rng ^= _rng << 5;
    return _rng;
  }

  private float NextRandomFloat()
    => (NextRandom() & 0x00FF_FFFFu) / (float)0x0100_0000u;
}
