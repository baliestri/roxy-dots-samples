// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Examples.Games.Core;
using static Roxy.Examples.Games.Games.BoidsEcosystem.BoidsComponents;
using static Roxy.Examples.Games.Games.BoidsEcosystem.BoidsManualSystems;

namespace Roxy.Examples.Games.Games.BoidsEcosystem;

public sealed class BoidsEcosystemGame : IMiniGame {
  private readonly static GameMetadata _metadata = new() {
    Id = "boids",
    Title = "Boids Ecosystem",
    Genre = "Predator-Prey Sandbox",
    Summary =
      "Handwritten IScheduledSystem implementations without source generation, Runtime.CreateWorld(INativeAllocator) live byte tracking, and World.GetStatistics().",
    ControlsHint = "Click the arena to spawn Food, Predators, or Obstacles. Switch tools via the action button.",
    FeatureBadges = [
      "Runtime.CreateWorld(INativeAllocator)", "INativeAllocator", "IScheduledSystem (manual)",
      "ISchedulable<T>", "ScheduleOrder", "ScheduleAccess", "World.GetStatistics()", "WorldStatistics"
    ],
    Actions = [
      new GameActionDescriptor(GameAction.ToggleTool, "Food / Predator / Obstacle"),
      new GameActionDescriptor(GameAction.SpawnWave, "Add 15 Boids")
    ]
  };

  private readonly TrackingAllocator _allocator;
  private readonly PreparedQuery _boidRenderQuery;
  private readonly PreparedQuery _foodRenderQuery;
  private readonly PreparedQuery _obstacleRenderQuery;
  private readonly PreparedQuery _predatorRenderQuery;
  private readonly Schedule _schedule;
  private readonly World _world;
  private bool _disposed;
  private uint _rng = 0x517CC1B7u;

  public BoidsEcosystemGame(WorkerPool workers) : this(new TrackingAllocator(), workers) {
  }

  public BoidsEcosystemGame(TrackingAllocator allocator, WorkerPool? workers = null) {
    ArgumentNullException.ThrowIfNull(allocator);
    _allocator = allocator;

    var builder = new RuntimeBuilder()
      .RegisterTag<BoidTag>("BoidTag")
      .RegisterTag<PredatorTag>("PredatorTag")
      .RegisterTag<FoodTag>("FoodTag")
      .RegisterTag<ObstacleTag>("ObstacleTag")
      .RegisterComponent<BoidMotion>("BoidMotion")
      .RegisterComponent<BoidVitals>("BoidVitals")
      .RegisterComponent<ObstacleBody>("ObstacleBody")
      .RegisterResource<BoidsStepState>("boids-state");

    if (workers is not null) {
      builder.UseWorkers(workers);
    }

    var runtime = builder.Build();
    _world = runtime.CreateWorld(_allocator);
    _schedule = _world.Schedule()
      .Group("Sim", static g => g.Add<BoidFlockingManualSystem>().Add<BoidIntegrateManualSystem>())
      .Build();

    _boidRenderQuery = _world.Query().All<BoidTag>().Read<BoidMotion>().Prepare();
    _predatorRenderQuery = _world.Query().All<PredatorTag>().Read<BoidMotion>().Prepare();
    _foodRenderQuery = _world.Query().All<FoodTag>().Read<BoidMotion>().Prepare();
    _obstacleRenderQuery = _world.Query().All<ObstacleTag>().Read<ObstacleBody>().Prepare();

    SeedEcosystem();
  }

  public GameMetadata Metadata => _metadata;

  public void Step(in InputFrame input, float deltaTime) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (deltaTime <= 0f) {
      return;
    }

    var state = ReadState();
    state.Dt = deltaTime;

    if (input.PointerJustPressed) {
      SpawnByTool(state.ToolMode, input.PointerX, input.PointerY);
    }

    _world.SetResource(in state);
    _schedule.Run();
  }

  public void TriggerAction(GameAction action, int argument = 0) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    switch (action) {
      case GameAction.ToggleTool:
        var state = ReadState();
        state.ToolMode = argument is >= 0 and <= 2 ? argument : (state.ToolMode + 1) % 3;
        _world.SetResource(in state);
        break;
      case GameAction.SpawnWave:
        SpawnBoids(15);
        break;
    }
  }

  public void Render(RenderBuffer buffer) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    buffer.AddFilledRect(0f, 0f, RenderBuffer.LOGICAL_WIDTH, RenderBuffer.LOGICAL_HEIGHT,
      RenderCommand.Color(10, 15, 22));
    DrawObstacles(buffer);
    DrawFoods(buffer);
    DrawBoids(buffer);
    DrawPredators(buffer);
  }

  public GameMetrics GetMetrics() {
    var stats = _world.GetStatistics();
    var state = ReadState();
    var tool = state.ToolMode switch {
      0 => "Food",
      1 => "Predator",
      var _ => "Obstacle"
    };

    return new GameMetrics {
      EntityCount = (int)stats.EntityCount,
      ArchetypeCount = stats.ArchetypeCount,
      ChunkCount = stats.ChunkCount,
      NativeAllocatedBytes = _allocator.AllocatedBytes,
      Score = (int)stats.EntityCount,
      Status = "Playing",
      Detail = $"Tool: {tool} | Peak native: {_allocator.PeakBytes} B | Chunks: {stats.ChunkCount}"
    };
  }

  public void Dispose() {
    if (_disposed) {
      return;
    }

    _disposed = true;
    _schedule.Dispose();
    _world.Dispose();
  }

  private BoidsStepState ReadState() {
    using var read = _world.Read();
    return read.Resource<BoidsStepState>();
  }

  private void SeedEcosystem() {
    _world.SetResource(new BoidsStepState {
      Dt = 1f / 60f,
      Width = RenderBuffer.LOGICAL_WIDTH,
      Height = RenderBuffer.LOGICAL_HEIGHT,
      ToolMode = 0
    });

    SpawnBoids(65);
    SpawnPredator(220f, 180f);
    SpawnPredator(740f, 360f);
    SpawnFood(480f, 270f);
    SpawnFood(320f, 160f);
    SpawnObstacle(480f, 270f);
  }

  private void SpawnByTool(int mode, float x, float y) {
    switch (mode) {
      case 0:
        SpawnFood(x, y);
        break;
      case 1:
        SpawnPredator(x, y);
        break;
      default:
        SpawnObstacle(x, y);
        break;
    }
  }

  private void SpawnBoids(int count) {
    for (var i = 0; i < count; i++) {
      var angle = NextRandomFloat() * MathF.Tau;
      var x = 60f + NextRandomFloat() * (RenderBuffer.LOGICAL_WIDTH - 120f);
      var y = 60f + NextRandomFloat() * (RenderBuffer.LOGICAL_HEIGHT - 120f);
      var e = _world.Create();
      _world.Add<BoidTag>(e);
      _world.Add(e, new BoidMotion(x, y, MathF.Cos(angle) * 110f, MathF.Sin(angle) * 110f));
      _world.Add(e, new BoidVitals(1f, 0));
    }
  }

  private void SpawnPredator(float x, float y) {
    var angle = NextRandomFloat() * MathF.Tau;
    var p = _world.Create();
    _world.Add<PredatorTag>(p);
    _world.Add(p, new BoidMotion(x, y, MathF.Cos(angle) * 115f, MathF.Sin(angle) * 115f));
  }

  private void SpawnFood(float x, float y) {
    var f = _world.Create();
    _world.Add<FoodTag>(f);
    _world.Add(f, new BoidMotion(x, y, 0f, 0f));
  }

  private void SpawnObstacle(float x, float y) {
    var o = _world.Create();
    _world.Add<ObstacleTag>(o);
    _world.Add(o, new ObstacleBody(x, y, 26f));
  }

  private void DrawObstacles(RenderBuffer buffer) {
    using var read = _obstacleRenderQuery.Read();
    foreach (var chunk in read) {
      var obs = chunk.Read<ObstacleBody>();
      for (var i = 0; i < obs.Length; i++) {
        buffer.AddFilledCircle(obs[i].X, obs[i].Y, obs[i].Radius, RenderCommand.Color(51, 65, 85));
        buffer.AddCircle(obs[i].X, obs[i].Y, obs[i].Radius, 2f, RenderCommand.Color(148, 163, 184));
      }
    }
  }

  private void DrawFoods(RenderBuffer buffer) {
    using var read = _foodRenderQuery.Read();
    foreach (var chunk in read) {
      var pos = chunk.Read<BoidMotion>();
      for (var i = 0; i < pos.Length; i++)
        buffer.AddFilledCircle(pos[i].X, pos[i].Y, 5f, RenderCommand.Color(52, 211, 153));
    }
  }

  private void DrawBoids(RenderBuffer buffer) {
    using var read = _boidRenderQuery.Read();
    foreach (var chunk in read) {
      foreach (var m in chunk.Read<BoidMotion>()) {
        var angle = MathF.Atan2(m.Vy, m.Vx);
        buffer.AddTriangle(m.X, m.Y, 7f, angle, 1.5f, RenderCommand.Color(56, 189, 248), 1);
      }
    }
  }

  private void DrawPredators(RenderBuffer buffer) {
    using var read = _predatorRenderQuery.Read();
    foreach (var chunk in read) {
      foreach (var m in chunk.Read<BoidMotion>()) {
        var angle = MathF.Atan2(m.Vy, m.Vx);
        buffer.AddTriangle(m.X, m.Y, 13f, angle, 2f, RenderCommand.Color(244, 63, 94));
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
