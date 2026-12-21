// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Frontier.Simulation.Components;
using Frontier.Simulation.Economy;
using Frontier.Simulation.Generation;
using Frontier.Simulation.World;

namespace Frontier.Simulation.Systems;

public sealed class BuildingSystems(Roxy.Entities.World world, TerrainGrid terrain) {
  private readonly PreparedQuery _buildingQuery = world.Query()
    .All<BuildingTag>()
    .Read<WorldPose>()
    .Write<BuildingState>()
    .Prepare();

  private readonly List<(float X, float Z, uint Seed)> _pendingHouseSpawns = new(8);

  public void Run(float dt) {
    ColonyStockpile stockpile;
    IslandMetadata island;
    using (var read = world.Read()) {
      stockpile = read.Resource<ColonyStockpile>();
      island = read.Resource<IslandMetadata>();
    }

    RecalculateModifiers(ref stockpile);
    TickActiveBuildings(dt, ref stockpile);
    world.SetResource(in stockpile);
    SpawnRecruitedColonists(island.Seed);
  }

  public void RecalculateModifiers(ref ColonyStockpile stockpile) {
    var storageCap = BuildingCatalog.BASE_STORAGE_CAP;
    var populationCap = BuildingCatalog.BASE_POPULATION_CAP;
    var marketBonusBps = 0;

    using var scope = _buildingQuery.Write();
    foreach (var chunk in scope) {
      var states = chunk.Write<BuildingState>();
      for (var i = 0; i < states.Length; i++) {
        if (states[i].Phase != BuildingPhase.Active &&
            states[i].Phase != BuildingPhase.Upgrading) {
          continue;
        }

        var tier = BuildingCatalog.GetTier(states[i].Kind, states[i].Level);
        storageCap += tier.StorageBonus;
        populationCap += tier.PopulationBonus;
        marketBonusBps = Math.Max(marketBonusBps, tier.MarketBonusBps);
      }
    }

    stockpile.StorageCap = storageCap;
    stockpile.PopulationCap = populationCap;
    stockpile.MarketBonusBps = marketBonusBps;
  }

  private void TickActiveBuildings(float dt, ref ColonyStockpile stockpile) {
    _pendingHouseSpawns.Clear();
    var speedScale = 1f + stockpile.MarketBonusBps / 10000f;

    using var scope = _buildingQuery.Write();
    foreach (var chunk in scope) {
      var poses = chunk.Read<WorldPose>();
      var states = chunk.Write<BuildingState>();

      for (var i = 0; i < states.Length; i++) {
        if (states[i].Phase != BuildingPhase.Active) {
          continue;
        }

        ProcessSingleBuilding(ref states[i], in poses[i], dt * speedScale, ref stockpile);
      }
    }
  }

  private void ProcessSingleBuilding(
    ref BuildingState state,
    in WorldPose pose,
    float scaledDt,
    ref ColonyStockpile stockpile) {
    var tier = BuildingCatalog.GetTier(state.Kind, state.Level);
    if (tier.CycleSeconds <= 0f) {
      return;
    }

    state.ProductionTimer += scaledDt;
    if (state.ProductionTimer < tier.CycleSeconds) {
      return;
    }

    state.ProductionTimer -= tier.CycleSeconds;
    switch (state.Kind) {
      case BuildingKind.House:
        TryQueueRecruitment(in pose, ref stockpile);
        break;
      case BuildingKind.Market:
        RunMarketTrickle(ref stockpile);
        break;
      case BuildingKind.LumberMill or BuildingKind.Masonry or BuildingKind.Bakery:
        TryRefineResource(in tier, ref stockpile);
        break;
    }
  }

  private void TryQueueRecruitment(in WorldPose pose, ref ColonyStockpile stockpile) {
    var projectedCount = stockpile.ColonistCount + _pendingHouseSpawns.Count;
    if (projectedCount >= stockpile.PopulationCap) {
      return;
    }

    if (stockpile.Rations >= 2) {
      stockpile.Rations -= 2;
    }
    else if (stockpile.Food >= 5) {
      stockpile.Food -= 5;
    }
    else {
      return;
    }

    _pendingHouseSpawns.Add((pose.X, pose.Z, (uint)(stockpile.ColonistCount + _pendingHouseSpawns.Count + 1)));
  }

  private void SpawnRecruitedColonists(uint seed) {
    if (_pendingHouseSpawns.Count == 0) {
      return;
    }

    ColonyStockpile stockpile;
    using (var read = world.Read()) {
      stockpile = read.Resource<ColonyStockpile>();
    }

    OccupationKind[] cycle = [
      OccupationKind.Builder,
      OccupationKind.Artisan,
      OccupationKind.Woodcutter,
      OccupationKind.Miner,
      OccupationKind.Gatherer
    ];

    foreach (var (hx, hz, idx) in _pendingHouseSpawns) {
      var nameId = stockpile.ColonistCount + 1;
      var occupation = cycle[nameId % cycle.Length];
      var sx = hx + 1.8f;
      var sz = hz + 1.8f;
      if (!terrain.IsWalkable(sx, sz)) {
        sx = stockpile.CampX;
        sz = stockpile.CampZ;
      }

      FrontierWorldFactory.SpawnColonist(world, terrain, sx, sz, 0f, occupation, nameId, seed ^ idx * 104729u);
      stockpile.ColonistCount++;
    }

    world.SetResource(in stockpile);
  }

  private static void TryRefineResource(in BuildingTierSpec tier, ref ColonyStockpile stockpile) {
    var available = ReadResource(in stockpile, tier.InputKind);
    var currentOutput = ReadResource(in stockpile, tier.OutputKind);
    if (available < tier.InputAmount ||
        currentOutput >= stockpile.StorageCap) {
      return;
    }

    WriteResource(ref stockpile, tier.InputKind, available - tier.InputAmount);
    WriteResource(ref stockpile, tier.OutputKind, Math.Min(stockpile.StorageCap, currentOutput + tier.OutputAmount));
  }

  private static void RunMarketTrickle(ref ColonyStockpile stockpile) {
    var lowest = stockpile.Wood <= stockpile.Stone && stockpile.Wood <= stockpile.Food
      ? ResourceKind.Wood
      : stockpile.Stone <= stockpile.Food
        ? ResourceKind.Stone
        : ResourceKind.Food;

    var current = ReadResource(in stockpile, lowest);
    if (current < stockpile.StorageCap) {
      WriteResource(ref stockpile, lowest, current + 1);
    }
  }

  private static int ReadResource(in ColonyStockpile s, ResourceKind kind)
    => kind switch {
      ResourceKind.Wood => s.Wood,
      ResourceKind.Stone => s.Stone,
      ResourceKind.Food => s.Food,
      ResourceKind.Planks => s.Planks,
      ResourceKind.CutStone => s.CutStone,
      ResourceKind.Rations => s.Rations,
      var _ => 0
    };

  private static void WriteResource(ref ColonyStockpile s, ResourceKind kind, int value) {
    switch (kind) {
      case ResourceKind.Wood:
        s.Wood = value;
        break;
      case ResourceKind.Stone:
        s.Stone = value;
        break;
      case ResourceKind.Food:
        s.Food = value;
        break;
      case ResourceKind.Planks:
        s.Planks = value;
        break;
      case ResourceKind.CutStone:
        s.CutStone = value;
        break;
      case ResourceKind.Rations:
        s.Rations = value;
        break;
    }
  }
}
