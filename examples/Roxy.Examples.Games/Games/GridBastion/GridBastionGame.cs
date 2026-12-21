// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using Roxy.Entities.Collections;
using Roxy.Entities.Memory;
using Roxy.Entities.Serialization;
using Roxy.Examples.Games.Core;
using static Roxy.Examples.Games.Games.GridBastion.BastionComponents;
using static Roxy.Examples.Games.Games.GridBastion.BastionSystems;

namespace Roxy.Examples.Games.Games.GridBastion;

public sealed class GridBastionGame : IMiniGame {
  private const int COLS = 20;
  private const int ROWS = 11;
  private const float CELL_SIZE = 48f;
  private const float ORIGIN_Y = 6f;
  private const int SPAWN_CELL = 5 * COLS + 0;
  private const int GOAL_CELL = 5 * COLS + (COLS - 1);

  private readonly static GameMetadata _metadata = new() {
    Id = "bastion",
    Title = "Grid Bastion",
    Genre = "Tower Defense",
    Summary =
      "BFS flow field over NativeQueue<T>, tower registry in NativeHashMap<TKey, TValue>, Concurrent + [RunBefore]/[RunAfter] schedule groups, and WorldSnapshot persistence.",
    ControlsHint =
      "Click grid cells to build towers without blocking the path. Switch Pulse/Cannon/Sell mode or Save/Load.",
    FeatureBadges = [
      "NativeQueue<T>", "NativeHashMap<TKey, TValue>", "Schedule", "RunConcurrently()", "[RunBefore<T>]",
      "[RunAfter<T>]", "[Resource]", "RegisterResource<T>", "WorldSnapshot"
    ],
    Actions = [
      new GameActionDescriptor(GameAction.ToggleTool, "Pulse / Cannon / Sell"),
      new GameActionDescriptor(GameAction.SpawnWave, "Next Wave"),
      new GameActionDescriptor(GameAction.SaveSnapshot, "Save State"),
      new GameActionDescriptor(GameAction.LoadSnapshot, "Load State")
    ]
  };

  private readonly Runtime _runtime;
  private NativeQueue<int> _bfsQueue;
  private CommandBuffer _commands = null!;
  private PreparedQuery _creepQuery = null!;
  private PreparedQuery _creepRenderQuery = null!;
  private bool _disposed;
  private NativeArray<int> _flowDistance;
  private NativeArray<int> _flowNext;
  private int _lastPendingCommands;
  private int _lastSnapshotBytes;
  private PreparedQuery _projQuery = null!;
  private PreparedQuery _projRenderQuery = null!;
  private byte[]? _savedSnapshot;
  private Schedule _schedule = null!;
  private PreparedQuery _sparkRenderQuery = null!;
  private long _totalCommandsApplied;
  private NativeHashMap<int, Entity> _towerByCell;
  private PreparedQuery _towerQuery = null!;
  private PreparedQuery _towerRenderQuery = null!;
  private World _world = null!;

  public GridBastionGame(WorkerPool workers) {
    ArgumentNullException.ThrowIfNull(workers);
    _runtime = new RuntimeBuilder()
      .AddModule<GamesModule>()
      .RegisterResource<BastionState>("bastion-state")
      .UseWorkers(workers)
      .Build();

    _towerByCell = new NativeHashMap<int, Entity>(256, NativeAllocators.Persistent);
    _flowDistance = new NativeArray<int>(COLS * ROWS, NativeAllocators.Persistent);
    _flowNext = new NativeArray<int>(COLS * ROWS, NativeAllocators.Persistent);
    _bfsQueue = new NativeQueue<int>(COLS * ROWS, NativeAllocators.Persistent);

    CreateFreshWorld();
    SeedGame();
  }

  public GameMetadata Metadata => _metadata;

  public void Step(in InputFrame input, float deltaTime) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (deltaTime <= 0f) {
      return;
    }

    var state = ReadState();
    if (state.Lives <= 0) {
      return;
    }

    state.StepDt = deltaTime;
    HandleGridClick(in input, ref state);
    UpdateWaveSpawning(ref state, deltaTime);
    UpdateCreepFlowVelocities();

    _world.SetResource(in state);
    _schedule.Run();

    state = ReadState();
    RunTowerFiringAndHits(ref state);
    _world.SetResource(in state);
    PlaybackFrameCommands();
  }

  public void TriggerAction(GameAction action, int argument = 0) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    switch (action) {
      case GameAction.ToggleTool:
        var state = ReadState();
        if (argument is >= 0 and <= 2) {
          state.SellMode = argument == 2 ? 1 : 0;
          if (argument < 2) {
            state.SelectedTowerKind = argument;
          }
        }
        else if (state.SellMode == 1) {
          state.SellMode = 0;
          state.SelectedTowerKind = 0;
        }
        else if (state.SelectedTowerKind == 0) {
          state.SelectedTowerKind = 1;
        }
        else {
          state.SellMode = 1;
        }

        _world.SetResource(in state);
        break;
      case GameAction.SpawnWave:
        var waveState = ReadState();
        SpawnWaveCreeps(ref waveState);
        waveState.Wave++;
        _world.SetResource(in waveState);
        PlaybackFrameCommands();
        break;
      case GameAction.SaveSnapshot:
        var writer = new ArrayBufferWriter<byte>(4096);
        WorldSnapshot.Write(_world, writer, new SnapshotOptions { IncludeResources = true });
        _savedSnapshot = writer.WrittenSpan.ToArray();
        _lastSnapshotBytes = _savedSnapshot.Length;
        break;
      case GameAction.LoadSnapshot:
        if (_savedSnapshot is not null) {
          RestoreSnapshot(_savedSnapshot);
        }

        break;
    }
  }

  public void Render(RenderBuffer buffer) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    DrawGrid(buffer);
    DrawTowers(buffer);
    DrawCreeps(buffer);
    DrawProjectiles(buffer);
    DrawSparks(buffer);
  }

  public GameMetrics GetMetrics() {
    var stats = _world.GetStatistics();
    var state = ReadState();
    var mode = state.SellMode == 1 ? "Sell" : state.SelectedTowerKind == 0 ? "Pulse (40g)" : "Cannon (75g)";
    return new GameMetrics {
      EntityCount = (int)stats.EntityCount,
      ArchetypeCount = stats.ArchetypeCount,
      ChunkCount = stats.ChunkCount,
      CommandsPending = _lastPendingCommands,
      TotalCommandsApplied = _totalCommandsApplied,
      LastSnapshotBytes = _lastSnapshotBytes,
      Score = state.Score,
      Status = state.Lives > 0 ? "Playing" : "Lost",
      Detail = $"Gold {state.Gold} | Lives {state.Lives} | Wave {state.Wave} | Mode: {mode}"
    };
  }

  public void Dispose() {
    if (_disposed) {
      return;
    }

    _disposed = true;
    _schedule.Dispose();
    _commands.Dispose();
    _world.Dispose();
    _towerByCell.Dispose();
    _flowDistance.Dispose();
    _flowNext.Dispose();
    _bfsQueue.Dispose();
  }

  private BastionState ReadState() {
    using var read = _world.Read();
    return read.Resource<BastionState>();
  }

  private void CreateFreshWorld() {
    _world = _runtime.CreateWorld();
    _commands = _world.CreateCommandBuffer();
    _schedule = _world.Schedule()
      .Group("Prep", static g => g.RunConcurrently().Add<TowerCooldownSystem>().Add<SparkDecaySystem>())
      .Group("Combat", static g => g.Add<CreepAdvanceSystem>().Add<ProjectileAdvanceSystem>())
      .Build();

    _towerQuery = _world.Query().All<BastionTowerTag>().Read<BastionGridCell>().Write<BastionTower>().Prepare();
    _towerRenderQuery = _world.Query().All<BastionTowerTag>().Read<BastionGridCell>().Read<BastionTower>().Prepare();
    _creepQuery = _world.Query().All<BastionCreepTag>().Write<BastionCreep>().Prepare();
    _creepRenderQuery = _world.Query().All<BastionCreepTag>().Read<BastionCreep>().Prepare();
    _projQuery = _world.Query().All<BastionProjectileTag>().Read<BastionProjectile>().Prepare();
    _projRenderQuery = _world.Query().All<BastionProjectileTag>().Read<BastionProjectile>().Prepare();
    _sparkRenderQuery = _world.Query().All<BastionSparkTag>().Read<BastionSpark>().Prepare();
  }

  private void SeedGame() {
    var state = new BastionState {
      Gold = 140,
      Lives = 20,
      Wave = 1,
      Score = 0,
      SelectedTowerKind = 0,
      SellMode = 0,
      WaveTimer = 0.5f,
      StepDt = 1f / 60f
    };

    _towerByCell.Clear();
    RecomputeFlowField();
    SpawnWaveCreeps(ref state);
    _world.SetResource(in state);
    PlaybackFrameCommands();
  }

  private void RestoreSnapshot(byte[] snapshot) {
    _lastSnapshotBytes = snapshot.Length;
    var nextWorld = _runtime.CreateWorld();
    WorldSnapshot.Read(nextWorld, snapshot, new SnapshotOptions { IncludeResources = true });

    _schedule.Dispose();
    _commands.Dispose();
    _world.Dispose();

    _world = nextWorld;
    _commands = _world.CreateCommandBuffer();
    _schedule = _world.Schedule()
      .Group("Prep", static g => g.RunConcurrently().Add<TowerCooldownSystem>().Add<SparkDecaySystem>())
      .Group("Combat", static g => g.Add<CreepAdvanceSystem>().Add<ProjectileAdvanceSystem>())
      .Build();

    _towerQuery = _world.Query().All<BastionTowerTag>().Read<BastionGridCell>().Write<BastionTower>().Prepare();
    _towerRenderQuery = _world.Query().All<BastionTowerTag>().Read<BastionGridCell>().Read<BastionTower>().Prepare();
    _creepQuery = _world.Query().All<BastionCreepTag>().Write<BastionCreep>().Prepare();
    _creepRenderQuery = _world.Query().All<BastionCreepTag>().Read<BastionCreep>().Prepare();
    _projQuery = _world.Query().All<BastionProjectileTag>().Read<BastionProjectile>().Prepare();
    _projRenderQuery = _world.Query().All<BastionProjectileTag>().Read<BastionProjectile>().Prepare();
    _sparkRenderQuery = _world.Query().All<BastionSparkTag>().Read<BastionSpark>().Prepare();

    RebuildTowerIndex();
    RecomputeFlowField();
  }

  private void RebuildTowerIndex() {
    _towerByCell.Clear();
    using var read = _towerRenderQuery.Read();
    foreach (var chunk in read) {
      var entities = chunk.Entities;
      var cells = chunk.Read<BastionGridCell>();
      for (var i = 0; i < entities.Length; i++) _towerByCell.TryAdd(cells[i].Row * COLS + cells[i].Col, entities[i]);
    }
  }

  private void HandleGridClick(in InputFrame input, ref BastionState state) {
    if (input is { PointerJustPressed: false, ActionSecondary: false }) {
      return;
    }

    var col = (int)(input.PointerX / CELL_SIZE);
    var row = (int)((input.PointerY - ORIGIN_Y) / CELL_SIZE);
    if (col is < 0 or >= COLS ||
        row is < 0 or >= ROWS) {
      return;
    }

    var cell = row * COLS + col;
    if (cell is SPAWN_CELL or GOAL_CELL) {
      return;
    }

    if (state.SellMode == 1 ||
        input.ActionSecondary) {
      if (_towerByCell.TryGetValue(cell, out var existing)) {
        _towerByCell.Remove(cell);
        _world.Destroy(existing);
        state.Gold += 25;
        RecomputeFlowField();
      }

      return;
    }

    if (_towerByCell.ContainsKey(cell)) {
      return;
    }

    var cost = state.SelectedTowerKind == 0 ? 40 : 75;
    if (state.Gold < cost) {
      return;
    }

    var tower = _world.Create();
    _towerByCell.Add(cell, tower);
    if (!RecomputeFlowField()) {
      _towerByCell.Remove(cell);
      _world.Destroy(tower);
      RecomputeFlowField();
      return;
    }

    _world.Add<BastionTowerTag>(tower);
    _world.Add(tower, new BastionGridCell(col, row));
    var spec = state.SelectedTowerKind == 0
      ? new BastionTower(0, 0.25f, 150f, 14)
      : new BastionTower(1, 0.8f, 210f, 36);
    _world.Add(tower, in spec);
    state.Gold -= cost;
  }

  private bool RecomputeFlowField() {
    var dist = _flowDistance.AsSpan();
    var next = _flowNext.AsSpan();
    dist.Fill(-1);
    next.Fill(-1);
    _bfsQueue.Clear();

    dist[GOAL_CELL] = 0;
    _bfsQueue.Enqueue(GOAL_CELL);

    Span<int> neighbors = stackalloc int[4];
    while (_bfsQueue.TryDequeue(out var cell)) {
      var col = cell % COLS;
      var row = cell / COLS;
      var nextDist = dist[cell] + 1;

      neighbors[0] = col > 0 ? cell - 1 : -1;
      neighbors[1] = col + 1 < COLS ? cell + 1 : -1;
      neighbors[2] = row > 0 ? cell - COLS : -1;
      neighbors[3] = row + 1 < ROWS ? cell + COLS : -1;

      for (var i = 0; i < 4; i++) {
        var nb = neighbors[i];
        if (nb < 0 ||
            dist[nb] >= 0 ||
            _towerByCell.ContainsKey(nb)) {
          continue;
        }

        dist[nb] = nextDist;
        next[nb] = cell;
        _bfsQueue.Enqueue(nb);
      }
    }

    return dist[SPAWN_CELL] >= 0;
  }

  private void UpdateWaveSpawning(ref BastionState state, float dt) {
    state.WaveTimer -= dt;
    if (state.WaveTimer > 0f) {
      return;
    }

    SpawnWaveCreeps(ref state);
    state.Wave++;
    state.WaveTimer = 7.5f;
  }

  private void SpawnWaveCreeps(ref BastionState state) {
    var count = 4 + state.Wave * 2;
    var hp = 26 + state.Wave * 14;
    var speed = 48f + Math.Min(36f, state.Wave * 2.5f);
    var spawnY = ORIGIN_Y + (5 + 0.5f) * CELL_SIZE;

    for (var i = 0; i < count; i++) {
      var creep = _commands.Create();
      _commands.Add<BastionCreepTag>(creep);
      _commands.Add(creep, new BastionCreep(12f - i * 22f, spawnY, 1f, 0f, speed, hp, hp, 12));
    }
  }

  private void UpdateCreepFlowVelocities() {
    var flow = _flowNext.AsReadOnlySpan();
    using var write = _creepQuery.Write();
    foreach (var chunk in write) {
      var creeps = chunk.Write<BastionCreep>();
      for (var i = 0; i < creeps.Length; i++) {
        ref var c = ref creeps[i];
        var col = Math.Clamp((int)(c.X / CELL_SIZE), 0, COLS - 1);
        var row = Math.Clamp((int)((c.Y - ORIGIN_Y) / CELL_SIZE), 0, ROWS - 1);
        var nextCell = flow[row * COLS + col];
        if (nextCell < 0) {
          c.Vx = 1f;
          c.Vy = 0f;
          continue;
        }

        var nextCol = nextCell % COLS;
        var nextRow = nextCell / COLS;
        var targetX = (nextCol + 0.5f) * CELL_SIZE;
        var targetY = ORIGIN_Y + (nextRow + 0.5f) * CELL_SIZE;
        var dx = targetX - c.X;
        var dy = targetY - c.Y;
        var d = MathF.Sqrt(dx * dx + dy * dy);
        if (d > 0.01f) {
          c.Vx = dx / d;
          c.Vy = dy / d;
        }
      }
    }
  }

  private void RunTowerFiringAndHits(ref BastionState state) {
    var goalCol = GOAL_CELL % COLS;
    var goalRow = GOAL_CELL / COLS;
    var goalX = (goalCol + 0.5f) * CELL_SIZE;
    var goalY = ORIGIN_Y + (goalRow + 0.5f) * CELL_SIZE;

    FireTowers();
    ResolveProjectileAndGoalCollisions(ref state, goalX, goalY);
  }

  private void FireTowers() {
    Span<(float X, float Y, int Kind, int Damage, float Range, Entity TowerEntity)> ready =
      stackalloc (float, float, int, int, float, Entity)[64];
    var readyCount = CollectReadyTowers(ready);
    if (readyCount == 0) {
      return;
    }

    Span<bool> fired = stackalloc bool[readyCount];
    AcquireTargetsAndFire(ready[..readyCount], fired);
    ResetFiredCooldowns(ready[..readyCount], fired);
  }

  private int CollectReadyTowers(
    Span<(float X, float Y, int Kind, int Damage, float Range, Entity TowerEntity)> ready) {
    var readyCount = 0;
    using var write = _towerQuery.Write();
    foreach (var chunk in write) {
      var entities = chunk.Entities;
      var cells = chunk.Read<BastionGridCell>();
      var towers = chunk.Write<BastionTower>();
      for (var i = 0; i < entities.Length && readyCount < ready.Length; i++) {
        if (towers[i].Cooldown > 0f) {
          continue;
        }

        var tx = (cells[i].Col + 0.5f) * CELL_SIZE;
        var ty = ORIGIN_Y + (cells[i].Row + 0.5f) * CELL_SIZE;
        ready[readyCount++] = (tx, ty, towers[i].Kind, towers[i].Damage, towers[i].Range, entities[i]);
      }
    }

    return readyCount;
  }

  private void AcquireTargetsAndFire(
    ReadOnlySpan<(float X, float Y, int Kind, int Damage, float Range, Entity TowerEntity)> ready, Span<bool> fired) {
    using var creepsRead = _creepRenderQuery.Read();
    for (var t = 0; t < ready.Length; t++) {
      var (tx, ty, kind, damage, range, _) = ready[t];
      var found = false;
      var bestX = 0f;
      var bestY = 0f;
      var bestDistSq = range * range;

      foreach (var chunk in creepsRead) {
        var creeps = chunk.Read<BastionCreep>();
        for (var c = 0; c < creeps.Length; c++) {
          var dx = creeps[c].X - tx;
          var dy = creeps[c].Y - ty;
          var d2 = dx * dx + dy * dy;
          if (d2 <= bestDistSq) {
            bestDistSq = d2;
            bestX = creeps[c].X;
            bestY = creeps[c].Y;
            found = true;
          }
        }
      }

      if (!found) {
        continue;
      }

      fired[t] = true;
      var dxTarget = bestX - tx;
      var dyTarget = bestY - ty;
      var d = MathF.Max(1f, MathF.Sqrt(dxTarget * dxTarget + dyTarget * dyTarget));
      var speed = kind == 0 ? 420f : 310f;
      var shot = _commands.Create();
      _commands.Add<BastionProjectileTag>(shot);
      _commands.Add(shot, new BastionProjectile(tx, ty, dxTarget / d * speed, dyTarget / d * speed, damage, 1.2f));
    }
  }

  private void ResetFiredCooldowns(
    ReadOnlySpan<(float X, float Y, int Kind, int Damage, float Range, Entity TowerEntity)> ready,
    ReadOnlySpan<bool> fired) {
    using var towerReset = _towerQuery.Write();
    foreach (var chunk in towerReset) {
      var entities = chunk.Entities;
      var towers = chunk.Write<BastionTower>();
      for (var i = 0; i < entities.Length; i++) {
        for (var t = 0; t < ready.Length; t++)
          if (fired[t] &&
              entities[i] == ready[t].TowerEntity) {
            towers[i].Cooldown = ready[t].Kind == 0 ? 0.45f : 1.05f;
          }
      }
    }
  }

  private void ResolveProjectileAndGoalCollisions(ref BastionState state, float goalX, float goalY) {
    Span<(Entity Entity, float X, float Y, int Damage)> shots = stackalloc (Entity, float, float, int)[64];
    var shotCount = 0;
    using (var projRead = _projQuery.Read()) {
      foreach (var chunk in projRead) {
        var entities = chunk.Entities;
        var projs = chunk.Read<BastionProjectile>();
        for (var i = 0; i < entities.Length && shotCount < shots.Length; i++)
          shots[shotCount++] = (entities[i], projs[i].X, projs[i].Y, projs[i].Damage);
      }
    }

    Span<bool> consumed = stackalloc bool[shotCount];
    using var creepWrite = _creepQuery.Write();
    foreach (var chunk in creepWrite) {
      var entities = chunk.Entities;
      var creeps = chunk.Write<BastionCreep>();
      for (var i = 0; i < creeps.Length; i++) {
        ref var creep = ref creeps[i];
        for (var s = 0; s < shotCount; s++) {
          if (consumed[s]) {
            continue;
          }

          var dx = creep.X - shots[s].X;
          var dy = creep.Y - shots[s].Y;
          if (dx * dx + dy * dy > 16f * 16f) {
            continue;
          }

          consumed[s] = true;
          _commands.Destroy(shots[s].Entity);
          creep.Hp -= shots[s].Damage;

          var spark = _commands.Create();
          _commands.Add<BastionSparkTag>(spark);
          _commands.Add(spark, new BastionSpark(creep.X, creep.Y, 0.2f, RenderCommand.Color(250, 204, 21)));
        }

        if (creep.Hp <= 0) {
          state.Gold += creep.Reward;
          state.Score += 100;
          _commands.Destroy(entities[i]);
          continue;
        }

        var gdx = creep.X - goalX;
        var gdy = creep.Y - goalY;
        if (gdx * gdx + gdy * gdy <= 20f * 20f) {
          state.Lives = Math.Max(0, state.Lives - 1);
          _commands.Destroy(entities[i]);
        }
      }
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

  private void DrawGrid(RenderBuffer buffer) {
    buffer.AddFilledRect(0f, 0f, RenderBuffer.LOGICAL_WIDTH, RenderBuffer.LOGICAL_HEIGHT,
      RenderCommand.Color(12, 17, 25));
    var flow = _flowNext.AsReadOnlySpan();
    for (var r = 0; r < ROWS; r++) {
      for (var c = 0; c < COLS; c++) {
        var x = c * CELL_SIZE;
        var y = ORIGIN_Y + r * CELL_SIZE;
        var cell = r * COLS + c;
        buffer.AddRect(x + 1f, y + 1f, CELL_SIZE - 2f, CELL_SIZE - 2f, 1f, RenderCommand.Color(28, 38, 52));
        if (cell == SPAWN_CELL) {
          buffer.AddFilledRect(x + 4f, y + 4f, CELL_SIZE - 8f, CELL_SIZE - 8f, RenderCommand.Color(244, 63, 94, 160));
        }
        else if (cell == GOAL_CELL) {
          buffer.AddFilledRect(x + 4f, y + 4f, CELL_SIZE - 8f, CELL_SIZE - 8f, RenderCommand.Color(16, 185, 129, 180));
        }
        else if (flow[cell] >= 0) {
          var nextCell = flow[cell];
          var nextCol = nextCell % COLS;
          var nextRow = nextCell / COLS;
          var cx = x + CELL_SIZE * 0.5f;
          var cy = y + CELL_SIZE * 0.5f;
          var nx = (nextCol + 0.5f) * CELL_SIZE;
          var ny = ORIGIN_Y + (nextRow + 0.5f) * CELL_SIZE;
          buffer.AddLine(cx, cy, cx + (nx - cx) * 0.28f, cy + (ny - cy) * 0.28f, 1.5f,
            RenderCommand.Color(56, 189, 248, 70));
        }
      }
    }
  }

  private void DrawTowers(RenderBuffer buffer) {
    using var read = _towerRenderQuery.Read();
    foreach (var chunk in read) {
      var cells = chunk.Read<BastionGridCell>();
      var towers = chunk.Read<BastionTower>();
      for (var i = 0; i < cells.Length; i++) {
        var cx = (cells[i].Col + 0.5f) * CELL_SIZE;
        var cy = ORIGIN_Y + (cells[i].Row + 0.5f) * CELL_SIZE;
        var color = towers[i].Kind == 0 ? RenderCommand.Color(56, 189, 248) : RenderCommand.Color(168, 85, 247);
        var r = (byte)(color >> 24 & 0xFFu);
        var g = (byte)(color >> 16 & 0xFFu);
        var b = (byte)(color >> 8 & 0xFFu);
        buffer.AddFilledRect(cx - 15f, cy - 15f, 30f, 30f, color);
        buffer.AddCircle(cx, cy, towers[i].Range, 1f, RenderCommand.Color(r, g, b, 35));
      }
    }
  }

  private void DrawCreeps(RenderBuffer buffer) {
    using var read = _creepRenderQuery.Read();
    foreach (var chunk in read) {
      foreach (var c in chunk.Read<BastionCreep>()) {
        var ratio = c.MaxHp > 0 ? Math.Clamp((float)c.Hp / c.MaxHp, 0f, 1f) : 0f;
        buffer.AddFilledCircle(c.X, c.Y, 10f, RenderCommand.Color(244, 63, 94));
        buffer.AddRing(c.X, c.Y, 14f, 2f, RenderCommand.Color(52, 211, 153), ratio);
      }
    }
  }

  private void DrawProjectiles(RenderBuffer buffer) {
    using var read = _projRenderQuery.Read();
    foreach (var chunk in read) {
      foreach (var proj in chunk.Read<BastionProjectile>())
        buffer.AddFilledCircle(proj.X, proj.Y, 4f, RenderCommand.Color(250, 204, 21));
    }
  }

  private void DrawSparks(RenderBuffer buffer) {
    using var read = _sparkRenderQuery.Read();
    foreach (var chunk in read) {
      foreach (var spark in chunk.Read<BastionSpark>()) buffer.AddCircle(spark.X, spark.Y, 12f, 2f, spark.Rgba);
    }
  }
}
