// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using System.Diagnostics;
using Frontier.Simulation.Components;
using Frontier.Simulation.Economy;
using Frontier.Simulation.Generation;
using Frontier.Simulation.Persistence;
using Frontier.Simulation.Systems;
using Frontier.Simulation.World;
using Roxy.Entities.Serialization;

namespace Frontier.Simulation;

public sealed class FrontierSimulation : IDisposable {
  private const float FIXED_DT = 1f / 60f;
  private const float MAX_FRAME_DT = 0.1f;

  private readonly Runtime _runtime;
  private float _accumulator;
  private BuildingSystems _buildings = null!;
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

  public TerrainOccupancy Occupancy { get; private set; } = null!;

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
    Occupancy.Dispose();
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
    Occupancy.Dispose();
    Terrain.Dispose();
    _accumulator = 0f;
    InitializeWorld(seed);
  }

  public byte[] ExportSave() {
    ObjectDisposedException.ThrowIf(_disposed, this);
    var writer = new ArrayBufferWriter<byte>(16384);
    FrontierSaveCodec.Encode(World, writer);
    return writer.WrittenSpan.ToArray();
  }

  public bool TryLoadSave(ReadOnlySpan<byte> data, out string error) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (!FrontierSaveCodec.TryDecode(data, out var _, out var payload, out error)) {
      return false;
    }

    Roxy.Entities.World? nextWorld = null;
    TerrainGrid? nextTerrain = null;
    TerrainOccupancy? nextOccupancy = null;

    try {
      (nextWorld, nextTerrain, nextOccupancy) = RestoreWorldState(payload);
    }
    catch (Exception ex) {
      nextOccupancy?.Dispose();
      nextTerrain?.Dispose();
      nextWorld?.Dispose();
      error = $"Failed to restore world snapshot: {ex.Message}";
      return false;
    }

    SwapWorldState(nextWorld, nextTerrain, nextOccupancy);
    error = string.Empty;
    return true;
  }

  private (Roxy.Entities.World World, TerrainGrid Terrain, TerrainOccupancy Occupancy) RestoreWorldState(
    ReadOnlySpan<byte> payload) {
    var nextWorld = _runtime.CreateWorld();
    WorldSnapshot.Read(nextWorld, payload, new SnapshotOptions { IncludeResources = true });

    IslandMetadata island;
    ColonyStockpile stockpile;
    using (var read = nextWorld.Read()) {
      island = read.Resource<IslandMetadata>();
      stockpile = read.Resource<ColonyStockpile>();
    }

    var nextRevision = _revision + 1u;
    var (nextTerrain, _) = IslandGenerator.GenerateTerrain(island.Seed, Workers, island.Width, island.Height,
      island.CellSize, nextRevision);
    island.TerrainRevision = nextRevision;
    nextWorld.SetResource(in island);

    stockpile.CampEntity = ResolveCampEntity(nextWorld);
    nextWorld.SetResource(in stockpile);

    var nextOccupancy = new TerrainOccupancy(nextTerrain.Width, nextTerrain.Height);
    nextOccupancy.Rebuild(nextWorld, nextTerrain);
    return (nextWorld, nextTerrain, nextOccupancy);
  }

  private static Entity ResolveCampEntity(Roxy.Entities.World world) {
    using var scope = world.Query().All<CampTag>().Prepare().Read();
    foreach (var chunk in scope) return chunk.Entities[0];

    return default;
  }

  private void SwapWorldState(
    Roxy.Entities.World nextWorld,
    TerrainGrid nextTerrain,
    TerrainOccupancy nextOccupancy) {
    _commands.Dispose();
    World.Dispose();
    Occupancy.Dispose();
    Terrain.Dispose();

    _revision++;
    _accumulator = 0f;
    World = nextWorld;
    Terrain = nextTerrain;
    Occupancy = nextOccupancy;
    BindWorldSystems();
  }

  public PlacementResult ValidatePlacement(BuildingKind kind, int gx, int gz) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    return BuildingPlacementService.ValidatePlacement(World, Terrain, Occupancy, kind, gx, gz);
  }

  public bool TryPlaceBuilding(BuildingKind kind, int gx, int gz) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    var placed = BuildingPlacementService.PlaceBuilding(World, Terrain, Occupancy, _commands, kind, gx, gz);
    if (placed) {
      FlushCommands();
    }

    return placed;
  }

  public bool TryUpgradeBuilding(Entity entity) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    return BuildingPlacementService.StartUpgrade(World, entity);
  }

  public bool TryDemolishBuilding(Entity entity) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    var removed = BuildingPlacementService.DemolishBuilding(World, Occupancy, _commands, entity);
    if (removed) {
      FlushCommands();
      RecalculateColonyModifiers();
    }

    return removed;
  }

  public int GetBuildingCount() {
    ObjectDisposedException.ThrowIf(_disposed, this);
    var total = 0;
    using var scope = World.Query().All<BuildingTag>().Prepare().Read();
    foreach (var chunk in scope) total += chunk.Entities.Length;

    return total;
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
    Occupancy = new TerrainOccupancy(Terrain.Width, Terrain.Height);
    Occupancy.Rebuild(World, Terrain);
    BindWorldSystems();
  }

  private void BindWorldSystems() {
    _commands = World.CreateCommandBuffer();
    _director = new ColonySystems.ColonyTaskDirector(World, Terrain, _commands);
    _buildings = new BuildingSystems(World, Terrain);
    _schedule = World.Schedule()
      .Group("Env", static g => g.Add<EnvironmentSystems.ResourceRegenerationSystem>())
      .Group("Colony", static g => g.Add<ColonySystems.NeedsDecaySystem>())
      .Build();
  }

  private void RunFixedTick() {
    EnvironmentSystems.AdvanceClockAndWeather(World);
    _schedule.Run();
    _director.Run(FIXED_DT);
    _buildings.Run(FIXED_DT);
    _director.StepMovement(FIXED_DT);
    FlushCommands();
  }

  private void FlushCommands() {
    _lastPendingCommands = _commands.GetStatistics().Count;
    if (_lastPendingCommands > 0) {
      var result = _commands.Playback();
      TotalCommandsApplied += result.AppliedCount;
    }

    _commands.Reset();
  }

  private void RecalculateColonyModifiers() {
    ColonyStockpile stockpile;
    using (var read = World.Read()) {
      stockpile = read.Resource<ColonyStockpile>();
    }

    _buildings.RecalculateModifiers(ref stockpile);
    World.SetResource(in stockpile);
  }
}
