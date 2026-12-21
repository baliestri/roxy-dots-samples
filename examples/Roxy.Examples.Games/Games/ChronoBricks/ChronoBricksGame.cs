// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using Roxy.Entities.Serialization;
using Roxy.Examples.Games.Core;
using static Roxy.Examples.Games.Games.ChronoBricks.BricksComponents;
using static Roxy.Examples.Games.Games.ChronoBricks.BricksSystems;

namespace Roxy.Examples.Games.Games.ChronoBricks;

public sealed class ChronoBricksGame : IMiniGame {
  private const int REWIND_CAPACITY = 90;
  private const int REWIND_STRIDE_FRAMES = 4;

  private readonly static GameMetadata _metadata = new() {
    Id = "bricks",
    Title = "Chrono Bricks",
    Genre = "Brick Breaker + Time Rewind",
    Summary =
      "Bricks powered by IEnableableComponent, reactive [WithChanged] detection, manual QueryColumn<T> iteration, and WorldSnapshot state Save/Load + time rewind.",
    ControlsHint = "A/D, Arrow keys, or pointer move the paddle. Q saves state, E loads, R or Space rewinds time.",
    FeatureBadges = [
      "IEnableableComponent", "[WithChanged<T>]", "PreparedQuery", "QueryRows", "QueryColumn<T>",
      "WorldSnapshot.Write", "WorldSnapshot.Read", "SnapshotOptions", "RegisterResource<T>"
    ],
    Actions = [
      new GameActionDescriptor(GameAction.SaveSnapshot, "Save State (Q)"),
      new GameActionDescriptor(GameAction.LoadSnapshot, "Load State (E)"),
      new GameActionDescriptor(GameAction.RewindStep, "Rewind (R)")
    ]
  };

  private readonly List<(Entity Entity, BallState Ball)> _ballScratch = new(8);
  private readonly List<byte[]> _rewindRing = new(REWIND_CAPACITY);

  private readonly Runtime _runtime;
  private PreparedQuery _ballQuery = null!;
  private PreparedQuery _ballRenderQuery = null!;
  private PreparedQuery _brickQuery = null!;
  private PreparedQuery _brickRenderQuery = null!;
  private CommandBuffer _commands = null!;
  private bool _disposed;
  private int _lastPendingCommands;
  private int _lastSnapshotBytes;
  private byte[]? _manualSnapshot;
  private PreparedQuery _paddleQuery = null!;
  private PreparedQuery _paddleRenderQuery = null!;
  private PreparedQuery _powerUpQuery = null!;
  private PreparedQuery _powerUpRenderQuery = null!;
  private long _totalCommandsApplied;
  private World _world = null!;

  public ChronoBricksGame(WorkerPool workers) {
    ArgumentNullException.ThrowIfNull(workers);
    _runtime = new RuntimeBuilder()
      .AddModule<GamesModule>()
      .RegisterResource<BricksGameState>("bricks-state")
      .UseWorkers(workers)
      .Build();

    CreateFreshWorld();
    SeedLevel();
  }

  public GameMetadata Metadata => _metadata;

  public void Step(in InputFrame input, float deltaTime) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (deltaTime <= 0f) {
      return;
    }

    if (input.ActionPrimary) {
      StepRewind();
      return;
    }

    var state = ReadState();
    if (state.Lives <= 0 ||
        state.RemainingBricks <= 0) {
      return;
    }

    if (state.FrameCounter % REWIND_STRIDE_FRAMES == 0) {
      PushRewindFrame();
    }

    state.FrameCounter++;
    state.WideTimer = MathF.Max(0f, state.WideTimer - deltaTime);
    UpdatePaddle(in input, in state, deltaTime, out var paddle);
    UpdateBalls(ref state, in paddle, deltaTime);
    UpdatePowerUps(ref state, in paddle, deltaTime);
    _world.SetResource(in state);

    BrickHitHighlightSystem.Prepare(_world).Run(default);
    BrickFlashDecaySystem.Prepare(_world).Run(new BrickFlashDecaySystem(deltaTime));
    PlaybackFrameCommands();
  }

  public void TriggerAction(GameAction action, int argument = 0) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    _ = argument;
    switch (action) {
      case GameAction.SaveSnapshot:
        _manualSnapshot = CaptureSnapshotBytes();
        _lastSnapshotBytes = _manualSnapshot.Length;
        break;
      case GameAction.LoadSnapshot:
        if (_manualSnapshot is not null) {
          RestoreFromBytes(_manualSnapshot);
        }

        break;
      case GameAction.RewindStep:
        StepRewind();
        break;
    }
  }

  public void Render(RenderBuffer buffer) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    buffer.AddFilledRect(0f, 0f, RenderBuffer.LOGICAL_WIDTH, RenderBuffer.LOGICAL_HEIGHT,
      RenderCommand.Color(14, 18, 28));
    DrawBricks(buffer);
    DrawPowerUps(buffer);
    DrawPaddle(buffer);
    DrawBalls(buffer);
  }

  public GameMetrics GetMetrics() {
    var stats = _world.GetStatistics();
    var state = ReadState();
    var status = state.Lives <= 0
      ? "Lost"
      : state.RemainingBricks <= 0
        ? "Won"
        : "Playing";
    return new GameMetrics {
      EntityCount = (int)stats.EntityCount,
      ArchetypeCount = stats.ArchetypeCount,
      ChunkCount = stats.ChunkCount,
      CommandsPending = _lastPendingCommands,
      TotalCommandsApplied = _totalCommandsApplied,
      LastSnapshotBytes = _lastSnapshotBytes,
      Score = state.Score,
      Status = status,
      Detail = $"Bricks {state.RemainingBricks} | Lives {state.Lives} | Rewind frames {_rewindRing.Count}"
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

  private BricksGameState ReadState() {
    using var read = _world.Read();
    return read.Resource<BricksGameState>();
  }

  private void CreateFreshWorld() {
    _world = _runtime.CreateWorld();
    _commands = _world.CreateCommandBuffer();
    PrepareQueries();
  }

  private void PrepareQueries() {
    _brickQuery = _world.Query().All<BrickTag>().Read<BrickPos>().Write<BrickHealth>().Read<BrickFlash>()
      .All<BrickActive>().Prepare();
    _brickRenderQuery = _world.Query().All<BrickTag>().Read<BrickPos>().Read<BrickHealth>().Read<BrickFlash>()
      .All<BrickActive>().Prepare();
    _ballQuery = _world.Query().All<BallTag>().Write<BallState>().Prepare();
    _ballRenderQuery = _world.Query().All<BallTag>().Read<BallState>().Prepare();
    _paddleQuery = _world.Query().All<PaddleTag>().Write<PaddleState>().Prepare();
    _paddleRenderQuery = _world.Query().All<PaddleTag>().Read<PaddleState>().Prepare();
    _powerUpQuery = _world.Query().All<PowerUpTag>().Write<PowerUpState>().Prepare();
    _powerUpRenderQuery = _world.Query().All<PowerUpTag>().Read<PowerUpState>().Prepare();
  }

  private void SeedLevel() {
    const int COLS = 12;
    const int ROWS = 5;
    const float BRICK_W = 68f;
    const float BRICK_H = 22f;
    const float GAP = 6f;
    var startX = (RenderBuffer.LOGICAL_WIDTH - (COLS * BRICK_W + (COLS - 1) * GAP)) * 0.5f;
    const float START_Y = 58f;

    uint[] rowColors = [
      RenderCommand.Color(244, 63, 94),
      RenderCommand.Color(251, 146, 60),
      RenderCommand.Color(250, 204, 21),
      RenderCommand.Color(52, 211, 153),
      RenderCommand.Color(56, 189, 248)
    ];

    for (var r = 0; r < ROWS; r++) {
      var hits = r < 2 ? 2 : 1;
      for (var c = 0; c < COLS; c++) {
        var bx = startX + c * (BRICK_W + GAP);
        var by = START_Y + r * (BRICK_H + GAP);
        var brick = _world.Create();
        _world.Add<BrickTag>(brick);
        _world.Add(brick, new BrickPos(bx, by, BRICK_W, BRICK_H));
        _world.Add(brick, new BrickHealth(hits, hits, rowColors[r], 0f));
        _world.Add(brick, new BrickFlash(0f));
        _world.Add<BrickActive>(brick);
      }
    }

    var paddle = _world.Create();
    _world.Add<PaddleTag>(paddle);
    _world.Add(paddle, new PaddleState(RenderBuffer.LOGICAL_WIDTH * 0.5f, RenderBuffer.LOGICAL_HEIGHT - 34f, 64f));

    SpawnBall(RenderBuffer.LOGICAL_WIDTH * 0.5f, RenderBuffer.LOGICAL_HEIGHT - 54f, 215f, -290f);

    var state = new BricksGameState {
      Score = 0,
      Lives = 3,
      Level = 1,
      RemainingBricks = COLS * ROWS,
      FrameCounter = 0,
      WideTimer = 0f
    };
    _world.SetResource(in state);
  }

  private void SpawnBall(float x, float y, float vx, float vy) {
    var ball = _world.Create();
    _world.Add<BallTag>(ball);
    _world.Add(ball, new BallState(x, y, vx, vy, 7f));
  }

  private void UpdatePaddle(in InputFrame input, in BricksGameState state, float dt, out PaddleState updated) {
    updated = new PaddleState(RenderBuffer.LOGICAL_WIDTH * 0.5f, RenderBuffer.LOGICAL_HEIGHT - 34f, 64f);
    using var write = _paddleQuery.Write();
    foreach (var chunk in write) {
      var paddles = chunk.Write<PaddleState>();
      for (var i = 0; i < paddles.Length; i++) {
        ref var p = ref paddles[i];
        p.HalfWidth = state.WideTimer > 0f ? 96f : 64f;
        if (MathF.Abs(input.MoveX) > 0.01f) {
          p.X += input.MoveX * 420f * dt;
        }
        else if (input.PointerDown) {
          p.X = input.PointerX;
        }

        p.X = Math.Clamp(p.X, p.HalfWidth + 10f, RenderBuffer.LOGICAL_WIDTH - p.HalfWidth - 10f);
        updated = p;
      }
    }
  }

  private void UpdateBalls(ref BricksGameState state, in PaddleState paddle, float dt) {
    _ballScratch.Clear();
    using (var writeBalls = _ballQuery.Write()) {
      foreach (var chunk in writeBalls) {
        var entities = chunk.Entities;
        var balls = chunk.Write<BallState>();
        for (var i = 0; i < balls.Length; i++) {
          var b = balls[i];
          StepSingleBall(ref b, in paddle, dt);
          _ballScratch.Add((entities[i], b));
        }
      }
    }

    var aliveBalls = 0;
    for (var i = 0; i < _ballScratch.Count; i++) {
      var (entity, ball) = _ballScratch[i];
      CollideBallWithBricks(ref ball, ref state);
      _ballScratch[i] = (entity, ball);
      if (ball.Y - ball.Radius > RenderBuffer.LOGICAL_HEIGHT + 16f) {
        _commands.Destroy(entity);
      }
      else {
        aliveBalls++;
      }
    }

    using (var write = _world.Write()) {
      foreach (var (entity, updatedBall) in _ballScratch) write.Set(entity, in updatedBall);
    }

    if (aliveBalls == 0 &&
        state.Lives > 0) {
      state.Lives--;
      if (state.Lives > 0) {
        var ball = _commands.Create();
        _commands.Add<BallTag>(ball);
        _commands.Add(ball, new BallState(paddle.X, paddle.Y - 20f, 200f, -295f, 7f));
      }
    }
  }

  private static void StepSingleBall(ref BallState b, in PaddleState paddle, float dt) {
    b.X += b.Vx * dt;
    b.Y += b.Vy * dt;

    if (b.X - b.Radius < 8f) {
      b.X = 8f + b.Radius;
      b.Vx = MathF.Abs(b.Vx);
    }
    else if (b.X + b.Radius > RenderBuffer.LOGICAL_WIDTH - 8f) {
      b.X = RenderBuffer.LOGICAL_WIDTH - 8f - b.Radius;
      b.Vx = -MathF.Abs(b.Vx);
    }

    if (b.Y - b.Radius < 8f) {
      b.Y = 8f + b.Radius;
      b.Vy = MathF.Abs(b.Vy);
    }

    if (b.Vy > 0f &&
        b.Y + b.Radius >= paddle.Y - 7f &&
        b.Y - b.Radius <= paddle.Y + 7f &&
        MathF.Abs(b.X - paddle.X) <= paddle.HalfWidth + b.Radius) {
      var norm = Math.Clamp((b.X - paddle.X) / paddle.HalfWidth, -1f, 1f);
      var speed = MathF.Sqrt(b.Vx * b.Vx + b.Vy * b.Vy);
      var angle = norm * 1.15f;
      b.Vx = MathF.Sin(angle) * speed;
      b.Vy = -MathF.Cos(angle) * speed;
      b.Y = paddle.Y - 7f - b.Radius;
    }
  }

  private void CollideBallWithBricks(ref BallState ball, ref BricksGameState state) {
    var posColumn = _brickQuery.Column<BrickPos>();
    var healthColumn = _brickQuery.Column<BrickHealth>();
    using var write = _brickQuery.Write();
    foreach (var chunk in write) {
      var rows = chunk.SelectedRows();
      var entities = chunk.Entities;
      var posSpan = chunk.Read(posColumn);
      var healthSpan = chunk.Write(healthColumn);

      for (var i = 0; i < entities.Length; i++) {
        if (!rows.Contains(i)) {
          continue;
        }

        var bp = posSpan[i];
        var nearestX = Math.Clamp(ball.X, bp.X, bp.X + bp.W);
        var nearestY = Math.Clamp(ball.Y, bp.Y, bp.Y + bp.H);
        var dx = ball.X - nearestX;
        var dy = ball.Y - nearestY;
        if (dx * dx + dy * dy > ball.Radius * ball.Radius) {
          continue;
        }

        if (MathF.Abs(dx) > MathF.Abs(dy)) {
          ball.Vx = -ball.Vx;
        }
        else {
          ball.Vy = -ball.Vy;
        }

        ref var health = ref healthSpan[i];
        health.HitsRemaining--;
        state.Score += 50;

        if (health.HitsRemaining <= 0) {
          state.RemainingBricks = Math.Max(0, state.RemainingBricks - 1);
          state.Score += 100;
          _commands.SetEnabled<BrickActive>(entities[i], false);

          if (entities[i].Index % 5 == 0) {
            var power = _commands.Create();
            _commands.Add<PowerUpTag>(power);
            _commands.Add(power,
              new PowerUpState(bp.X + bp.W * 0.5f, bp.Y + bp.H * 0.5f, 115f, (int)(entities[i].Index & 1u)));
          }
        }

        return;
      }
    }
  }

  private void UpdatePowerUps(ref BricksGameState state, in PaddleState paddle, float dt) {
    using var write = _powerUpQuery.Write();
    foreach (var chunk in write) {
      var entities = chunk.Entities;
      var items = chunk.Write<PowerUpState>();
      for (var i = 0; i < items.Length; i++) {
        ref var item = ref items[i];
        item.Y += item.Vy * dt;

        if (MathF.Abs(item.X - paddle.X) <= paddle.HalfWidth + 10f &&
            MathF.Abs(item.Y - paddle.Y) <= 16f) {
          if (item.Kind == 0) {
            var b = _commands.Create();
            _commands.Add<BallTag>(b);
            _commands.Add(b, new BallState(paddle.X, paddle.Y - 22f, -190f, -290f, 7f));
          }
          else {
            state.WideTimer = 8f;
          }

          state.Score += 150;
          _commands.Destroy(entities[i]);
          continue;
        }

        if (item.Y > RenderBuffer.LOGICAL_HEIGHT + 20f) {
          _commands.Destroy(entities[i]);
        }
      }
    }
  }

  private byte[] CaptureSnapshotBytes() {
    var writer = new ArrayBufferWriter<byte>(4096);
    WorldSnapshot.Write(_world, writer, new SnapshotOptions { IncludeResources = true });
    return writer.WrittenSpan.ToArray();
  }

  private void PushRewindFrame() {
    var bytes = CaptureSnapshotBytes();
    _lastSnapshotBytes = bytes.Length;
    if (_rewindRing.Count >= REWIND_CAPACITY) {
      _rewindRing.RemoveAt(0);
    }

    _rewindRing.Add(bytes);
  }

  private void StepRewind() {
    if (_rewindRing.Count == 0) {
      return;
    }

    var lastIndex = _rewindRing.Count - 1;
    var snapshot = _rewindRing[lastIndex];
    _rewindRing.RemoveAt(lastIndex);
    RestoreFromBytes(snapshot);
  }

  private void RestoreFromBytes(byte[] bytes) {
    _lastSnapshotBytes = bytes.Length;
    var nextWorld = _runtime.CreateWorld();
    WorldSnapshot.Read(nextWorld, bytes, new SnapshotOptions { IncludeResources = true });

    _commands.Dispose();
    _world.Dispose();
    _world = nextWorld;
    _commands = _world.CreateCommandBuffer();
    PrepareQueries();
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

  private void DrawBricks(RenderBuffer buffer) {
    using var read = _brickRenderQuery.Read();
    foreach (var chunk in read) {
      var rows = chunk.SelectedRows();
      var pos = chunk.Read<BrickPos>();
      var health = chunk.Read<BrickHealth>();
      var flash = chunk.Read<BrickFlash>();
      for (var i = 0; i < pos.Length; i++) {
        if (!rows.Contains(i)) {
          continue;
        }

        var fill = flash[i].Remaining > 0f
          ? RenderCommand.Color(255, 255, 255)
          : health[i].BaseColor;
        buffer.AddFilledRect(pos[i].X, pos[i].Y, pos[i].W, pos[i].H, fill);
        if (health[i].HitsRemaining > 1) {
          buffer.AddRect(pos[i].X + 2f, pos[i].Y + 2f, pos[i].W - 4f, pos[i].H - 4f, 1.5f,
            RenderCommand.Color(255, 255, 255, 180));
        }
      }
    }
  }

  private void DrawPowerUps(RenderBuffer buffer) {
    using var read = _powerUpRenderQuery.Read();
    foreach (var chunk in read) {
      var items = chunk.Read<PowerUpState>();
      for (var i = 0; i < items.Length; i++) {
        var color = items[i].Kind == 0 ? RenderCommand.Color(56, 189, 248) : RenderCommand.Color(168, 85, 247);
        buffer.AddFilledRect(items[i].X - 8f, items[i].Y - 8f, 16f, 16f, color);
      }
    }
  }

  private void DrawPaddle(RenderBuffer buffer) {
    using var read = _paddleRenderQuery.Read();
    foreach (var chunk in read) {
      foreach (var p in chunk.Read<PaddleState>())
        buffer.AddFilledRect(p.X - p.HalfWidth, p.Y - 7f, p.HalfWidth * 2f, 14f, RenderCommand.Color(226, 232, 240));
    }
  }

  private void DrawBalls(RenderBuffer buffer) {
    using var read = _ballRenderQuery.Read();
    foreach (var chunk in read) {
      foreach (var ball in chunk.Read<BallState>())
        buffer.AddFilledCircle(ball.X, ball.Y, ball.Radius, RenderCommand.Color(250, 204, 21));
    }
  }
}
