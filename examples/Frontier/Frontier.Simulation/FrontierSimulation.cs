// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics;
using Frontier.Simulation.Components;
using Frontier.Simulation.Generation;
using Frontier.Simulation.Systems;
using Frontier.Simulation.World;

namespace Frontier.Simulation;

public sealed class FrontierSimulation : IDisposable {
  private const float FIXED_DT = 1f / 60f;
  private const float MAX_FRAME_DT = 0.1f;

  private readonly Runtime _runtime;
  private float _accumulator;
  private CommandBuffer _commands = null!;
  private ColonySystems.ColonyTaskDirector _director = null!;
  private bool _disposed;
  private int _lastPendingCommands;
  private uint _revision;
  private Schedule _schedule = null!;

  public FrontierSimulation(uint seed, WorkerPool workers) {
    ArgumentNullException.ThrowIfNull(workers);
    Workers = workers;
    _runtime = FrontierWorldFactory.BuildRuntime(workers);
    InitializeWorld(seed);
  }

  public Roxy.Entities.World World { get; private set; } = null!;

  public TerrainGrid Terrain { get; private set; } = null!;

  public WorkerPool Workers { get; }

  public double LastStepMs { get; private set; }
  public long TotalCommandsApplied { get; private set; }

  public void Dispose() {
    if (_disposed) {
      return;
    }

    _disposed = true;
    _commands.Dispose();
    World.Dispose();
    Terrain.Dispose();
  }

  public void SetTimeControl(bool paused, int speedMultiplier) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    SimulationClock clock;
    using (var read = World.Read()) {
      clock = read.Resource<SimulationClock>();
    }

    clock.IsPaused = (byte)(paused ? 1 : 0);
    clock.SpeedMultiplier = Math.Clamp(speedMultiplier, 1, 4);
    World.SetResource(in clock);
  }

  public void Regenerate(uint seed) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    _commands.Dispose();
    World.Dispose();
    Terrain.Dispose();
    _accumulator = 0f;
    InitializeWorld(seed);
  }

  public void Step(float frameDeltaTime) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    var start = Stopwatch.GetTimestamp();

    SimulationClock clock;
    using (var read = World.Read()) {
      clock = read.Resource<SimulationClock>();
    }

    if (clock.IsPaused != 0) {
      LastStepMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
      return;
    }

    var clamped = Math.Clamp(frameDeltaTime, 0f, MAX_FRAME_DT);
    _accumulator += clamped * Math.Max(1, clock.SpeedMultiplier);

    var steps = 0;
    while (_accumulator >= FIXED_DT &&
           steps < 8) {
      RunFixedTick();
      _accumulator -= FIXED_DT;
      steps++;
    }

    LastStepMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
  }

  public CommandBufferStatistics GetCommandStats()
    => _commands.GetStatistics();

  private void InitializeWorld(uint seed) {
    _revision++;
    (World, Terrain) = FrontierWorldFactory.CreateAndSeed(_runtime, seed, Workers, _revision);
    _commands = World.CreateCommandBuffer();
    _director = new ColonySystems.ColonyTaskDirector(World, Terrain, _commands);
    _schedule = World.Schedule()
      .Group("Env", static g => g.Add<EnvironmentSystems.ResourceRegenerationSystem>())
      .Group("Colony", static g => g.Add<ColonySystems.NeedsDecaySystem>())
      .Build();
  }

  private void RunFixedTick() {
    EnvironmentSystems.AdvanceClockAndWeather(World);
    _schedule.Run();
    _director.Run(FIXED_DT);
    _director.StepMovement(FIXED_DT);

    _lastPendingCommands = _commands.GetStatistics().Count;
    if (_lastPendingCommands > 0) {
      var result = _commands.Playback();
      TotalCommandsApplied += result.AppliedCount;
    }

    _commands.Reset();
  }
}
