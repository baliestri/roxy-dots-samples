// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using System.Text.Json;
using Frontier.Rendering;
using Frontier.Simulation;
using Frontier.Simulation.Components;
using Frontier.Simulation.Generation;

namespace Frontier.Bridge;

public sealed class FrontierHost : IDisposable {
  private readonly RenderExtractor _extractor;
  private readonly WorkerPool _workers;
  private bool _disposed;
  private Entity _selectedEntity;

  public FrontierHost(uint seed = 42u) {
    var desiredWorkers = WorkerPool.IsMultithreadingSupported
      ? Math.Clamp(Environment.ProcessorCount - 1, 0, 4)
      : 0;
    _workers = new WorkerPool(desiredWorkers);
    Simulation = new FrontierSimulation(seed, _workers);
    _extractor = new RenderExtractor();
    _extractor.Extract(Simulation, _selectedEntity);
  }

  public FrontierSimulation Simulation { get; }

  public void Dispose() {
    if (_disposed) {
      return;
    }

    _disposed = true;
    _extractor.Dispose();
    Simulation.Dispose();
    _workers.Dispose();
  }

  public void StepAndExtract(float dt) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    Simulation.Step(dt);
    _extractor.Extract(Simulation, _selectedEntity);
  }

  public void SetTimeControl(bool paused, int speedMultiplier) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    Simulation.SetTimeControl(paused, speedMultiplier);
    _extractor.Extract(Simulation, _selectedEntity);
  }

  public void Regenerate(uint seed) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    _selectedEntity = default;
    Simulation.Regenerate(seed);
    _extractor.Extract(Simulation, _selectedEntity);
  }

  public void SelectByPickingId(uint pickingId) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    _selectedEntity = _extractor.ResolvePickingEntity(pickingId);
    _extractor.Extract(Simulation, _selectedEntity);
  }

  public int GetTerrainVertexCount() => _extractor.TerrainVertexCount;

  public int GetTerrainIndexCount() => _extractor.TerrainIndexCount;

  public int GetInstanceCount() => _extractor.InstanceCount;

  public int GetBatchCount() => _extractor.BatchCount;

  public uint GetTerrainRevision() => _extractor.ExtractedTerrainRevision;

  public ReadOnlySpan<byte> GetTerrainVertexBytes() => _extractor.TerrainVertexBytes;

  public ReadOnlySpan<byte> GetTerrainIndexBytes() => _extractor.TerrainIndexBytes;

  public ReadOnlySpan<byte> GetInstanceBytes() => _extractor.InstanceBytes;

  public ReadOnlySpan<byte> GetBatchBytes() => _extractor.BatchBytes;

  public ReadOnlySpan<byte> GetEnvironmentBytes() => _extractor.EnvironmentBytes;

  public void WriteHudSnapshotJson(IBufferWriter<byte> writer) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    using var read = Simulation.World.Read();
    var clock = read.Resource<SimulationClock>();
    var weather = read.Resource<WeatherState>();
    var stockpile = read.Resource<ColonyStockpile>();
    var island = read.Resource<IslandMetadata>();

    using var json = new Utf8JsonWriter(writer);
    json.WriteStartObject();
    json.WriteNumber("seed", island.Seed);
    json.WriteNumber("terrainRevision", island.TerrainRevision);
    json.WriteNumber("wood", stockpile.Wood);
    json.WriteNumber("stone", stockpile.Stone);
    json.WriteNumber("food", stockpile.Food);
    json.WriteNumber("colonists", stockpile.ColonistCount);
    json.WriteNumber("day", clock.DayCount);
    json.WriteNumber("timeOfDay", clock.TimeOfDay);
    json.WriteBoolean("paused", clock.IsPaused != 0);
    json.WriteNumber("speed", clock.SpeedMultiplier);
    json.WriteString("weather", weather.Condition.ToString());
    json.WriteNumber("temperatureC", MathF.Round(weather.TemperatureC, 1));
    json.WritePropertyName("selected");
    WriteSelectedJson(json, read, in stockpile);
    json.WriteEndObject();
  }

  public void WriteTelemetryJson(IBufferWriter<byte> writer) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    var stats = Simulation.World.GetStatistics();
    var cmdStats = Simulation.GetCommandStats();

    using var json = new Utf8JsonWriter(writer);
    json.WriteStartObject();
    json.WriteNumber("entityCount", stats.EntityCount);
    json.WriteNumber("archetypeCount", stats.ArchetypeCount);
    json.WriteNumber("chunkCount", stats.ChunkCount);
    json.WriteNumber("activePayloadBytes", stats.ActivePayloadBytes);
    json.WriteNumber("peakPayloadBytes", stats.PeakPayloadBytes);
    json.WriteNumber("queryPlanCount", stats.QueryPlanCount);
    json.WriteNumber("commandsRecorded", stats.CommandsRecorded);
    json.WriteNumber("commandsExecuted", stats.CommandsExecuted);
    json.WriteNumber("pendingCommands", cmdStats.Count);
    json.WriteNumber("resourceCount", stats.ResourceCount);
    json.WriteNumber("resourceBytes", stats.ResourceBytes);
    json.WriteNumber("workers", _workers.Workers);
    json.WriteBoolean("multithreadingSupported", WorkerPool.IsMultithreadingSupported);
    json.WriteNumber("simMs", Simulation.LastStepMs);
    json.WriteNumber("extractMs", _extractor.LastExtractMs);
    json.WriteNumber("instanceCount", _extractor.InstanceCount);
    json.WriteNumber("drawBatches", _extractor.BatchCount);
    json.WriteNumber("terrainRevision", _extractor.ExtractedTerrainRevision);
    json.WriteNumber("commandsAppliedTotal", Simulation.TotalCommandsApplied);
    json.WriteEndObject();
  }

  private void WriteSelectedJson(Utf8JsonWriter json, ReadScope read, in ColonyStockpile stockpile) {
    if (_selectedEntity == default ||
        !Simulation.World.Exists(_selectedEntity)) {
      json.WriteNullValue();
      return;
    }

    json.WriteStartObject();
    if (read.Has<ColonistTag>(_selectedEntity)) {
      var profile = read.Get<ColonistProfile>(_selectedEntity);
      var needs = read.Get<ColonistNeeds>(_selectedEntity);
      var task = read.Get<ColonistTask>(_selectedEntity);
      var load = read.Get<CarryLoad>(_selectedEntity);
      json.WriteString("kind", "Colonist");
      json.WriteString("title", $"Colonist #{profile.NameId}");
      json.WriteString("subtitle", profile.Occupation.ToString());
      json.WriteString("detail",
        $"Task: {task.State} | Carry: {load.Amount}/{load.MaxCarry} {load.Kind} | Energy {(int)(needs.Energy * 100f)}%");
    }
    else if (read.Has<ResourceNode>(_selectedEntity)) {
      var node = read.Get<ResourceNode>(_selectedEntity);
      json.WriteString("kind", "Resource");
      json.WriteString("title", $"{node.Kind} Deposit");
      json.WriteString("subtitle", $"Remaining {node.Remaining}/{node.MaxAmount}");
      json.WriteString("detail", node.Remaining > 0 ? "Available for harvest" : "Regenerating");
    }
    else if (read.Has<CampTag>(_selectedEntity)) {
      json.WriteString("kind", "Camp");
      json.WriteString("title", "Frontier Camp");
      json.WriteString("subtitle", "Central Stockpile");
      json.WriteString("detail", $"Wood {stockpile.Wood} | Stone {stockpile.Stone} | Food {stockpile.Food}");
    }
    else {
      json.WriteString("kind", "World");
      json.WriteString("title", "Vegetation");
      json.WriteString("subtitle", "Wild Flora");
      json.WriteString("detail", "Ambient island flora");
    }

    json.WriteEndObject();
  }
}
