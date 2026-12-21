// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Frontier.Simulation.Components;
using Frontier.Simulation.Economy;
using Frontier.Simulation.Generation;

namespace Frontier.Simulation.World;

public static class FrontierWorldFactory {
  private const int INITIAL_COLONISTS = 12;
  public const float DAY_LENGTH_SECONDS = 90f;

  public static Runtime BuildRuntime(WorkerPool workers) {
    ArgumentNullException.ThrowIfNull(workers);
    return new RuntimeBuilder()
      .AddModule<FrontierModule>()
      .RegisterResource<SimulationClock>("simulation-clock")
      .RegisterResource<WeatherState>("weather-state")
      .RegisterResource<ColonyStockpile>("colony-stockpile")
      .RegisterResource<IslandMetadata>("island-metadata")
      .UseWorkers(workers)
      .Build();
  }

  public static (Roxy.Entities.World World, TerrainGrid Terrain) CreateAndSeed(
    Runtime runtime,
    uint seed,
    WorkerPool workers,
    uint terrainRevision = 1u) {
    ArgumentNullException.ThrowIfNull(runtime);
    ArgumentNullException.ThrowIfNull(workers);

    var (terrain, metadata, campOrigin) = IslandGenerator.Generate(seed, workers, revision: terrainRevision);
    var world = runtime.CreateWorld();

    var camp = SpawnCamp(world, campOrigin.X, campOrigin.Y, campOrigin.Z);
    SpawnEnvironmentObjects(world, terrain, seed, campOrigin.X, campOrigin.Z);
    SpawnColonists(world, terrain, seed, campOrigin.X, campOrigin.Z);

    world.SetResource(new SimulationClock {
      Tick = 0,
      ElapsedSeconds = 0f,
      TimeOfDay = 0.35f,
      DayCount = 1,
      StepDt = 1f / 60f,
      SpeedMultiplier = 1,
      IsPaused = 0
    });

    world.SetResource(new WeatherState {
      TemperatureC = 19f,
      Condition = WeatherCondition.Clear,
      CloudDensity = 0.2f,
      WindX = 0.7f,
      WindZ = 0.3f
    });

    world.SetResource(new ColonyStockpile {
      Wood = 20,
      Stone = 10,
      Food = 25,
      StorageCap = BuildingCatalog.BASE_STORAGE_CAP,
      PopulationCap = BuildingCatalog.BASE_POPULATION_CAP,
      ColonistCount = INITIAL_COLONISTS,
      CampEntity = camp,
      CampX = campOrigin.X,
      CampY = campOrigin.Y,
      CampZ = campOrigin.Z
    });

    world.SetResource(in metadata);
    return (world, terrain);
  }

  public static uint PackRgba(byte r, byte g, byte b, byte a = 255)
    => (uint)r << 24 | (uint)g << 16 | (uint)b << 8 | a;

  private static Entity SpawnCamp(Roxy.Entities.World world, float x, float y, float z) {
    var camp = world.Create();
    world.Add<CampTag>(camp);
    world.Add(camp, new WorldPose {
      X = x,
      Y = y,
      Z = z,
      Yaw = 0f,
      ScaleX = 1.6f,
      ScaleY = 1.6f,
      ScaleZ = 1.6f
    });
    world.Add(camp, new RenderVisual {
      MeshId = (uint)MeshKind.Camp,
      MaterialId = 1u,
      TintRgba = PackRgba(214, 158, 92),
      VisualFlags = 0u
    });
    world.Add<SelectedFlag>(camp);
    world.Add(camp, new Health { Current = 250f, Max = 250f });

    using var write = world.Write();
    write.SetEnabled<SelectedFlag>(camp, false);
    return camp;
  }

  private static void SpawnEnvironmentObjects(
    Roxy.Entities.World world,
    TerrainGrid terrain,
    uint seed,
    float campX,
    float campZ) {
    var span = terrain.Cells.AsReadOnlySpan();
    for (var gz = 4; gz < terrain.Height - 4; gz += 3) {
      for (var gx = 4; gx < terrain.Width - 4; gx += 3) {
        var cell = span[gz * terrain.Width + gx];
        if (cell.Walkable == 0) {
          continue;
        }

        TrySpawnCellObject(world, terrain, in cell, gx, gz, seed, campX, campZ);
      }
    }
  }

  private static void TrySpawnCellObject(
    Roxy.Entities.World world,
    TerrainGrid terrain,
    in TerrainCell cell,
    int gx,
    int gz,
    uint seed,
    float campX,
    float campZ) {
    var jitterX = (Noise2D.Hash01(gx, gz, seed + 701u) - 0.5f) * terrain.CellSize * 2.2f;
    var jitterZ = (Noise2D.Hash01(gx, gz, seed + 907u) - 0.5f) * terrain.CellSize * 2.2f;
    var (wx, wz) = terrain.CellToWorld(gx, gz);
    wx += jitterX;
    wz += jitterZ;

    var dx = wx - campX;
    var dz = wz - campZ;
    if (dx * dx + dz * dz < 49f ||
        !terrain.IsWalkable(wx, wz)) {
      return;
    }

    var wy = terrain.SampleHeight(wx, wz);
    var roll = Noise2D.Hash01(gx, gz, seed + 1201u);
    var yaw = Noise2D.Hash01(gx, gz, seed + 1501u) * MathF.Tau;
    var scale = 0.85f + Noise2D.Hash01(gx, gz, seed + 1709u) * 0.45f;

    if (cell.Biome == BiomeKind.Forest &&
        roll < 0.42f) {
      SpawnResourceNode(world, ResourceKind.Wood, MeshKind.Tree, 30, 2.2f, wx, wy, wz, yaw, scale,
        PackRgba(62, 134, 72));
    }
    else if (cell.Biome == BiomeKind.Meadow &&
             roll < 0.14f) {
      SpawnResourceNode(world, ResourceKind.Wood, MeshKind.Tree, 25, 2.2f, wx, wy, wz, yaw, scale * 0.9f,
        PackRgba(74, 148, 78));
    }
    else if (cell.Biome == BiomeKind.HighlandRock &&
             roll < 0.36f) {
      SpawnResourceNode(world, ResourceKind.Stone, MeshKind.Rock, 40, 2.8f, wx, wy, wz, yaw, scale,
        PackRgba(148, 156, 166));
    }
    else if (cell.Biome is BiomeKind.Meadow or BiomeKind.Sand &&
             roll is >= 0.14f and < 0.24f) {
      SpawnResourceNode(world, ResourceKind.Food, MeshKind.Bush, 20, 1.8f, wx, wy, wz, yaw, scale * 0.85f,
        PackRgba(190, 92, 86));
    }
    else if (cell.Biome is BiomeKind.Meadow or BiomeKind.Forest &&
             roll >= 0.72f) {
      SpawnGrass(world, wx, wy, wz, yaw, scale * 0.75f);
    }
  }

  private static void SpawnGrass(Roxy.Entities.World world, float x, float y, float z, float yaw, float scale) {
    var grass = world.Create();
    world.Add<VegetationTag>(grass);
    world.Add(grass, new WorldPose {
      X = x,
      Y = y,
      Z = z,
      Yaw = yaw,
      ScaleX = scale,
      ScaleY = scale,
      ScaleZ = scale
    });
    world.Add(grass, new RenderVisual {
      MeshId = (uint)MeshKind.Grass,
      MaterialId = 2u,
      TintRgba = PackRgba(96, 164, 78),
      VisualFlags = 2u
    });
  }

  private static void SpawnResourceNode(
    Roxy.Entities.World world,
    ResourceKind kind,
    MeshKind mesh,
    int amount,
    float gatherDuration,
    float x,
    float y,
    float z,
    float yaw,
    float scale,
    uint tint) {
    var entity = world.Create();
    world.Add(entity, new WorldPose {
      X = x,
      Y = y,
      Z = z,
      Yaw = yaw,
      ScaleX = scale,
      ScaleY = scale,
      ScaleZ = scale
    });
    world.Add(entity, new RenderVisual {
      MeshId = (uint)mesh,
      MaterialId = 1u,
      TintRgba = tint,
      VisualFlags = mesh is MeshKind.Tree or MeshKind.Bush ? 2u : 0u
    });
    world.Add(entity, new ResourceNode {
      Kind = kind,
      Remaining = amount,
      MaxAmount = amount,
      GatherDuration = gatherDuration,
      RegenCooldown = 25f,
      RegenTimer = 0f
    });
    world.Add<NodeDepleted>(entity);
    world.Add<SelectedFlag>(entity);

    using var write = world.Write();
    write.SetEnabled<NodeDepleted>(entity, false);
    write.SetEnabled<SelectedFlag>(entity, false);
  }

  public static void SpawnColonist(
    Roxy.Entities.World world,
    TerrainGrid terrain,
    float x,
    float z,
    float yaw,
    OccupationKind occupation,
    int nameId,
    uint traitSeed) {
    ArgumentNullException.ThrowIfNull(world);
    ArgumentNullException.ThrowIfNull(terrain);

    var wy = terrain.SampleHeight(x, z);
    var colonist = world.Create();
    world.Add<ColonistTag>(colonist);
    world.Add(colonist, new WorldPose {
      X = x,
      Y = wy,
      Z = z,
      Yaw = yaw,
      ScaleX = 1f,
      ScaleY = 1f,
      ScaleZ = 1f
    });
    world.Add(colonist, new MoveVelocity { Speed = 4.6f });
    world.Add(colonist, new RenderVisual {
      MeshId = (uint)MeshKind.Colonist,
      MaterialId = 3u,
      TintRgba = ResolveOccupationTint(occupation),
      VisualFlags = 0u
    });
    world.Add(colonist, new ColonistProfile {
      NameId = nameId,
      Occupation = occupation,
      TraitSeed = traitSeed
    });
    world.Add(colonist, new ColonistNeeds { Energy = 1f, Hunger = 1f });
    world.Add(colonist, new ColonistTask { State = TaskState.Idle });
    world.Add(colonist, new CarryLoad { Kind = ResourceKind.None, Amount = 0, MaxCarry = 5 });
    world.Add(colonist, new Health { Current = 100f, Max = 100f });
    world.Add<SelectedFlag>(colonist);

    using var write = world.Write();
    write.SetEnabled<SelectedFlag>(colonist, false);
  }

  private static uint ResolveOccupationTint(OccupationKind occupation)
    => occupation switch {
      OccupationKind.Woodcutter => PackRgba(212, 132, 74),
      OccupationKind.Miner => PackRgba(108, 152, 206),
      OccupationKind.Gatherer => PackRgba(118, 176, 108),
      OccupationKind.Builder => PackRgba(230, 178, 68),
      OccupationKind.Artisan => PackRgba(168, 118, 210),
      var _ => PackRgba(200, 200, 200)
    };

  private static void SpawnColonists(
    Roxy.Entities.World world,
    TerrainGrid terrain,
    uint seed,
    float campX,
    float campZ) {
    OccupationKind[] occupations = [
      OccupationKind.Woodcutter,
      OccupationKind.Miner,
      OccupationKind.Gatherer,
      OccupationKind.Builder,
      OccupationKind.Woodcutter,
      OccupationKind.Miner,
      OccupationKind.Gatherer,
      OccupationKind.Builder,
      OccupationKind.Woodcutter,
      OccupationKind.Miner,
      OccupationKind.Gatherer,
      OccupationKind.Artisan
    ];

    for (var i = 0; i < INITIAL_COLONISTS; i++) {
      var angle = i * (MathF.Tau / INITIAL_COLONISTS);
      var radius = 3.2f + i % 3 * 0.9f;
      var wx = campX + MathF.Cos(angle) * radius;
      var wz = campZ + MathF.Sin(angle) * radius;
      SpawnColonist(world, terrain, wx, wz, angle, occupations[i % occupations.Length], i + 1,
        seed ^ (uint)(i * 7919 + 1));
    }
  }
}
