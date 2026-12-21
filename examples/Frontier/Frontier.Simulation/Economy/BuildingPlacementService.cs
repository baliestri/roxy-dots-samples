// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Frontier.Simulation.Components;
using Frontier.Simulation.Generation;
using Frontier.Simulation.World;

namespace Frontier.Simulation.Economy;

public static class BuildingPlacementService {
  public static PlacementResult ValidatePlacement(
    Roxy.Entities.World world,
    TerrainGrid terrain,
    TerrainOccupancy occupancy,
    BuildingKind kind,
    int gx,
    int gz) {
    ArgumentNullException.ThrowIfNull(world);
    ArgumentNullException.ThrowIfNull(terrain);
    ArgumentNullException.ThrowIfNull(occupancy);

    var def = BuildingCatalog.GetDefinition(kind);
    var (wx, wz) = terrain.CellToWorld(gx, gz);
    var wy = terrain.SampleHeight(wx, wz);

    if (!occupancy.IsAreaBuildable(gx, gz, def.HalfExtentCells, out var areaReason)) {
      return new PlacementResult(false, areaReason, wx, wy, wz);
    }

    var tier = BuildingCatalog.GetTier(kind, 1);
    ColonyStockpile stockpile;
    using (var read = world.Read()) {
      stockpile = read.Resource<ColonyStockpile>();
    }

    return tier.Cost.CanAfford(in stockpile)
      ? new PlacementResult(true, "Ready", wx, wy, wz)
      : new PlacementResult(false, "Insufficient resources", wx, wy, wz);
  }

  public static bool PlaceBuilding(
    Roxy.Entities.World world,
    TerrainGrid terrain,
    TerrainOccupancy occupancy,
    CommandBuffer commands,
    BuildingKind kind,
    int gx,
    int gz) {
    ArgumentNullException.ThrowIfNull(world);
    ArgumentNullException.ThrowIfNull(terrain);
    ArgumentNullException.ThrowIfNull(occupancy);
    ArgumentNullException.ThrowIfNull(commands);

    var check = ValidatePlacement(world, terrain, occupancy, kind, gx, gz);
    if (!check.Valid) {
      return false;
    }

    var def = BuildingCatalog.GetDefinition(kind);
    var tier = BuildingCatalog.GetTier(kind, 1);

    ColonyStockpile stockpile;
    using (var read = world.Read()) {
      stockpile = read.Resource<ColonyStockpile>();
    }

    tier.Cost.DeductFrom(ref stockpile);
    world.SetResource(in stockpile);

    ClearOverlappingVegetation(world, commands, check.WorldX, check.WorldZ,
      (def.HalfExtentCells + 0.65f) * terrain.CellSize);
    SpawnBuildingEntity(world, kind, def.HalfExtentCells, tier.WorkSeconds, gx, gz, check.WorldX, check.WorldY,
      check.WorldZ);
    occupancy.MarkFootprint(gx, gz, def.HalfExtentCells, OccupancyFlags.Building);
    return true;
  }

  public static bool StartUpgrade(Roxy.Entities.World world, Entity entity) {
    ArgumentNullException.ThrowIfNull(world);
    if (entity == default ||
        !world.Exists(entity)) {
      return false;
    }

    BuildingState state;
    ColonyStockpile stockpile;
    using (var read = world.Read()) {
      if (!read.Has<BuildingState>(entity)) {
        return false;
      }

      state = read.Get<BuildingState>(entity);
      stockpile = read.Resource<ColonyStockpile>();
    }

    if (state.Phase != BuildingPhase.Active ||
        state.Level >= BuildingCatalog.MAX_LEVEL) {
      return false;
    }

    var nextLevel = (byte)(state.Level + 1);
    var nextTier = BuildingCatalog.GetTier(state.Kind, nextLevel);
    if (!nextTier.Cost.CanAfford(in stockpile)) {
      return false;
    }

    nextTier.Cost.DeductFrom(ref stockpile);
    world.SetResource(in stockpile);

    using var write = world.Write();
    ref var writable = ref write.Get<BuildingState>(entity);
    writable.TargetLevel = nextLevel;
    writable.Phase = BuildingPhase.Upgrading;
    writable.WorkProgress = 0f;
    writable.WorkRequired = nextTier.WorkSeconds;

    ref var visual = ref write.Get<RenderVisual>(entity);
    visual = ResolveVisual(state.Kind, state.Level, BuildingPhase.Upgrading);
    return true;
  }

  public static bool DemolishBuilding(
    Roxy.Entities.World world,
    TerrainOccupancy occupancy,
    CommandBuffer commands,
    Entity entity) {
    ArgumentNullException.ThrowIfNull(world);
    ArgumentNullException.ThrowIfNull(occupancy);
    ArgumentNullException.ThrowIfNull(commands);

    if (entity == default ||
        !world.Exists(entity)) {
      return false;
    }

    BuildingState state;
    ColonyStockpile stockpile;
    using (var read = world.Read()) {
      if (!read.Has<BuildingState>(entity)) {
        return false;
      }

      state = read.Get<BuildingState>(entity);
      stockpile = read.Resource<ColonyStockpile>();
    }

    var refundLevel = state.Phase == BuildingPhase.Constructing ? (byte)1 : state.Level;
    BuildingCatalog.GetCumulativeCost(state.Kind, refundLevel).CreditHalfRefund(ref stockpile);
    world.SetResource(in stockpile);

    occupancy.ClearFootprint(state.GridX, state.GridZ, state.HalfExtentCells, OccupancyFlags.Building);
    commands.Destroy(entity);
    return true;
  }

  public static RenderVisual ResolveVisual(BuildingKind kind, byte level, BuildingPhase phase) {
    var tint = kind switch {
      BuildingKind.House => FrontierWorldFactory.PackRgba(214, 152, 98),
      BuildingKind.LumberMill => FrontierWorldFactory.PackRgba(178, 128, 76),
      BuildingKind.Masonry => FrontierWorldFactory.PackRgba(162, 168, 174),
      BuildingKind.Bakery => FrontierWorldFactory.PackRgba(212, 118, 86),
      BuildingKind.Warehouse => FrontierWorldFactory.PackRgba(148, 122, 94),
      BuildingKind.Market => FrontierWorldFactory.PackRgba(196, 162, 84),
      var _ => FrontierWorldFactory.PackRgba(200, 180, 140)
    };

    var tierOffset = (uint)Math.Clamp((int)level, 1, BuildingCatalog.MAX_LEVEL) - 1u;
    var resolvedMesh = phase == BuildingPhase.Constructing
      ? (uint)MeshKind.Scaffold
      : (uint)MeshKind.HouseLv1 + ((uint)kind - 1u) * 3u + tierOffset;

    return new RenderVisual {
      MeshId = resolvedMesh,
      MaterialId = 1u,
      TintRgba = tint,
      VisualFlags = phase == BuildingPhase.Active ? 0u : 4u
    };
  }

  private static void ClearOverlappingVegetation(
    Roxy.Entities.World world,
    CommandBuffer commands,
    float worldX,
    float worldZ,
    float radius) {
    var rSq = radius * radius;
    using var scope = world.Query().All<VegetationTag>().Read<WorldPose>().Prepare().Read();
    foreach (var chunk in scope) {
      var entities = chunk.Entities;
      var poses = chunk.Read<WorldPose>();
      for (var i = 0; i < entities.Length; i++) {
        var dx = poses[i].X - worldX;
        var dz = poses[i].Z - worldZ;
        if (dx * dx + dz * dz <= rSq) {
          commands.Destroy(entities[i]);
        }
      }
    }
  }

  private static void SpawnBuildingEntity(
    Roxy.Entities.World world,
    BuildingKind kind,
    byte halfExtent,
    float workRequired,
    int gx,
    int gz,
    float wx,
    float wy,
    float wz) {
    var building = world.Create();
    world.Add<BuildingTag>(building);
    world.Add(building, new BuildingState {
      Kind = kind,
      Level = 1,
      TargetLevel = 1,
      Phase = BuildingPhase.Constructing,
      WorkProgress = 0f,
      WorkRequired = workRequired,
      ProductionTimer = 0f,
      GridX = gx,
      GridZ = gz,
      HalfExtentCells = halfExtent
    });
    world.Add(building, new WorldPose {
      X = wx,
      Y = wy,
      Z = wz,
      Yaw = 0f,
      ScaleX = 1f,
      ScaleY = 1f,
      ScaleZ = 1f
    });
    world.Add(building, ResolveVisual(kind, 1, BuildingPhase.Constructing));
    world.Add<SelectedFlag>(building);
    world.Add(building, new Health { Current = 300f, Max = 300f });

    using var write = world.Write();
    write.SetEnabled<SelectedFlag>(building, false);
  }
}
