// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using System.Text.Json;
using Frontier.Rendering;
using Frontier.Simulation;
using Frontier.Simulation.Components;
using Frontier.Simulation.Economy;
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

  public PlacementResult ValidatePlacement(BuildingKind kind, int gx, int gz) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    return Simulation.ValidatePlacement(kind, gx, gz);
  }

  public void WritePlacementValidationJson(IBufferWriter<byte> writer, int rawKind, int gx, int gz) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    var result = BuildingCatalog.TryParseKind(rawKind, out var kind)
      ? Simulation.ValidatePlacement(kind, gx, gz)
      : new PlacementResult(false, "Unknown building kind", 0f, 0f, 0f);

    using var json = new Utf8JsonWriter(writer);
    json.WriteStartObject();
    json.WriteBoolean("valid", result.Valid);
    json.WriteString("reason", result.Reason);
    json.WriteNumber("worldX", result.WorldX);
    json.WriteNumber("worldY", result.WorldY);
    json.WriteNumber("worldZ", result.WorldZ);
    json.WriteEndObject();
  }

  public bool TryPlaceBuilding(BuildingKind kind, int gx, int gz) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (!Simulation.TryPlaceBuilding(kind, gx, gz)) {
      return false;
    }

    _extractor.Extract(Simulation, _selectedEntity);
    return true;
  }

  public bool TryPlaceBuilding(int rawKind, int gx, int gz)
    => BuildingCatalog.TryParseKind(rawKind, out var kind) && TryPlaceBuilding(kind, gx, gz);

  public bool TryUpgradeSelectedBuilding() {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (!Simulation.TryUpgradeBuilding(_selectedEntity)) {
      return false;
    }

    _extractor.Extract(Simulation, _selectedEntity);
    return true;
  }

  public bool TryDemolishSelectedBuilding() {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (!Simulation.TryDemolishBuilding(_selectedEntity)) {
      return false;
    }

    _selectedEntity = default;
    _extractor.Extract(Simulation, _selectedEntity);
    return true;
  }

  public byte[] ExportSave() {
    ObjectDisposedException.ThrowIf(_disposed, this);
    return Simulation.ExportSave();
  }

  public bool TryLoadSave(ReadOnlySpan<byte> data, out string error) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (!Simulation.TryLoadSave(data, out error)) {
      return false;
    }

    _selectedEntity = default;
    _extractor.Extract(Simulation, _selectedEntity);
    return true;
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

  public void WriteBuildingCatalogJson(IBufferWriter<byte> writer) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    using var json = new Utf8JsonWriter(writer);
    json.WriteStartArray();
    foreach (var def in BuildingCatalog.AllDefinitions) {
      json.WriteStartObject();
      json.WriteNumber("kind", (int)def.Kind);
      json.WriteString("name", def.DisplayName);
      json.WriteString("summary", def.Summary);
      json.WriteNumber("halfExtentCells", def.HalfExtentCells);
      json.WritePropertyName("tiers");
      WriteTiersJson(json, def.Tiers);
      json.WriteEndObject();
    }

    json.WriteEndArray();
  }

  public void WriteHudSnapshotJson(IBufferWriter<byte> writer) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    var buildingCount = Simulation.GetBuildingCount();
    using var read = Simulation.World.Read();
    var clock = read.Resource<SimulationClock>();
    var weather = read.Resource<WeatherState>();
    var stockpile = read.Resource<ColonyStockpile>();
    var island = read.Resource<IslandMetadata>();

    using var json = new Utf8JsonWriter(writer);
    json.WriteStartObject();
    json.WriteNumber("seed", island.Seed);
    json.WriteNumber("terrainRevision", island.TerrainRevision);
    WriteStockpileHudJson(json, in stockpile, buildingCount);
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

  private static void WriteStockpileHudJson(Utf8JsonWriter json, in ColonyStockpile stockpile, int buildingCount) {
    json.WriteNumber("wood", stockpile.Wood);
    json.WriteNumber("stone", stockpile.Stone);
    json.WriteNumber("food", stockpile.Food);
    json.WriteNumber("planks", stockpile.Planks);
    json.WriteNumber("cutStone", stockpile.CutStone);
    json.WriteNumber("rations", stockpile.Rations);
    json.WriteNumber("storageCap", stockpile.StorageCap);
    json.WriteNumber("populationCap", stockpile.PopulationCap);
    json.WriteNumber("marketBonusPct", stockpile.MarketBonusBps / 100);
    json.WriteNumber("colonists", stockpile.ColonistCount);
    json.WriteNumber("buildings", buildingCount);
  }

  private static void WriteTiersJson(Utf8JsonWriter json, IReadOnlyList<BuildingTierSpec> tiers) {
    json.WriteStartArray();
    foreach (var tier in tiers) {
      json.WriteStartObject();
      json.WriteNumber("level", tier.Level);
      json.WriteNumber("workSeconds", tier.WorkSeconds);
      json.WritePropertyName("cost");
      WriteResourceBundleJson(json, tier.Cost);
      json.WriteEndObject();
    }

    json.WriteEndArray();
  }

  private static void WriteResourceBundleJson(Utf8JsonWriter json, ResourceBundle cost) {
    json.WriteStartObject();
    json.WriteNumber("wood", cost.Wood);
    json.WriteNumber("stone", cost.Stone);
    json.WriteNumber("food", cost.Food);
    json.WriteNumber("planks", cost.Planks);
    json.WriteNumber("cutStone", cost.CutStone);
    json.WriteNumber("rations", cost.Rations);
    json.WriteEndObject();
  }

  private void WriteSelectedJson(Utf8JsonWriter json, ReadScope read, in ColonyStockpile stockpile) {
    if (_selectedEntity == default ||
        !Simulation.World.Exists(_selectedEntity)) {
      json.WriteNullValue();
      return;
    }

    json.WriteStartObject();
    if (read.Has<BuildingTag>(_selectedEntity)) {
      WriteSelectedBuildingJson(json, read.Get<BuildingState>(_selectedEntity), in stockpile);
    }
    else if (read.Has<ColonistTag>(_selectedEntity)) {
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
      json.WriteString("detail",
        $"Wood {stockpile.Wood} | Stone {stockpile.Stone} | Food {stockpile.Food} | Cap {stockpile.StorageCap}");
    }
    else {
      json.WriteString("kind", "World");
      json.WriteString("title", "Vegetation");
      json.WriteString("subtitle", "Wild Flora");
      json.WriteString("detail", "Ambient island flora");
    }

    json.WriteEndObject();
  }

  private static void WriteSelectedBuildingJson(
    Utf8JsonWriter json,
    in BuildingState state,
    in ColonyStockpile stockpile) {
    var def = BuildingCatalog.GetDefinition(state.Kind);
    json.WriteString("kind", "Building");
    json.WriteString("title", def.DisplayName);
    json.WriteString("subtitle", $"Lv {state.Level}/{BuildingCatalog.MAX_LEVEL} - {state.Phase}");

    var pct = state.WorkRequired > 0f
      ? Math.Clamp((int)(state.WorkProgress / state.WorkRequired * 100f), 0, 100)
      : 100;
    var detail = state.Phase == BuildingPhase.Active
      ? def.Summary
      : $"Work progress {pct}%";
    json.WriteString("detail", detail);
    json.WriteNumber("buildingKind", (int)state.Kind);
    json.WriteNumber("level", state.Level);
    json.WriteNumber("maxLevel", BuildingCatalog.MAX_LEVEL);
    json.WriteString("phase", state.Phase.ToString());
    json.WriteBoolean("canDemolish", true);
    WriteUpgradeStatusJson(json, in state, in stockpile);
  }

  private static void WriteUpgradeStatusJson(
    Utf8JsonWriter json,
    in BuildingState state,
    in ColonyStockpile stockpile) {
    if (state.Level >= BuildingCatalog.MAX_LEVEL) {
      json.WriteBoolean("canUpgrade", false);
      json.WriteString("upgradeBlockedReason", "Maximum level reached");
      json.WriteNull("upgradeCost");
      return;
    }

    var nextTier = BuildingCatalog.GetTier(state.Kind, (byte)(state.Level + 1));
    var canAfford = nextTier.Cost.CanAfford(in stockpile);
    var isActive = state.Phase == BuildingPhase.Active;
    var blockedReason = !isActive
      ? "Construction in progress"
      : canAfford
        ? string.Empty
        : "Insufficient resources";

    json.WriteBoolean("canUpgrade", isActive && canAfford);
    json.WriteString("upgradeBlockedReason", blockedReason);
    json.WritePropertyName("upgradeCost");
    WriteResourceBundleJson(json, nextTier.Cost);
  }
}
