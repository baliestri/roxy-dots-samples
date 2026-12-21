// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics;
using System.Runtime.InteropServices;
using Frontier.Simulation;
using Frontier.Simulation.Components;
using Frontier.Simulation.Generation;
using Frontier.Simulation.World;
using Roxy.Entities.Collections;
using Roxy.Entities.Memory;

namespace Frontier.Rendering;

public sealed class RenderExtractor : IDisposable {
  private readonly List<List<RenderInstance>> _meshBuckets = new(32);
  private NativeList<RenderMeshBatch> _batches = new(32, NativeAllocators.Persistent);
  private World? _boundWorld;
  private bool _disposed;
  private NativeArray<RenderEnvironmentState> _env = new(1, NativeAllocators.Persistent);
  private NativeList<RenderInstance> _instances = new(2048, NativeAllocators.Persistent);
  private NativeList<Entity> _pickingEntities = new(2048, NativeAllocators.Persistent);
  private PreparedQuery? _renderQuery;
  private NativeList<uint> _terrainIndices = new(128 * 128 * 6, NativeAllocators.Persistent);
  private NativeList<TerrainVertex> _terrainVertices = new(128 * 128, NativeAllocators.Persistent);

  public RenderExtractor() {
    EnsureBucketCapacity((int)MeshKind.MarketLv3);
  }

  public int TerrainVertexCount => _terrainVertices.Length;
  public int TerrainIndexCount => _terrainIndices.Length;
  public int InstanceCount => _instances.Length;
  public int BatchCount => _batches.Length;
  public uint ExtractedTerrainRevision { get; private set; }

  public double LastExtractMs { get; private set; }

  public ReadOnlySpan<byte> TerrainVertexBytes
    => MemoryMarshal.AsBytes(_terrainVertices.AsReadOnlySpan());

  public ReadOnlySpan<byte> TerrainIndexBytes
    => MemoryMarshal.AsBytes(_terrainIndices.AsReadOnlySpan());

  public ReadOnlySpan<byte> InstanceBytes
    => MemoryMarshal.AsBytes(_instances.AsReadOnlySpan());

  public ReadOnlySpan<byte> BatchBytes
    => MemoryMarshal.AsBytes(_batches.AsReadOnlySpan());

  public ReadOnlySpan<byte> EnvironmentBytes
    => MemoryMarshal.AsBytes(_env.AsReadOnlySpan());

  public void Dispose() {
    if (_disposed) {
      return;
    }

    _disposed = true;
    _terrainVertices.Dispose();
    _terrainIndices.Dispose();
    _instances.Dispose();
    _batches.Dispose();
    _pickingEntities.Dispose();
    _env.Dispose();
  }

  public Entity ResolvePickingEntity(uint pickingId)
    => pickingId == 0 || pickingId > (uint)_pickingEntities.Length
      ? default
      : _pickingEntities[(int)pickingId - 1];

  public void Extract(FrontierSimulation simulation, Entity selectedEntity) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    var start = Stopwatch.GetTimestamp();

    var world = simulation.World;
    if (!ReferenceEquals(_boundWorld, world)) {
      _boundWorld = world;
      _renderQuery = world.Query().Read<WorldPose>().Read<RenderVisual>().Prepare();
      ExtractedTerrainRevision = 0;
    }

    SimulationClock clock;
    WeatherState weather;
    IslandMetadata island;
    using (var read = world.Read()) {
      clock = read.Resource<SimulationClock>();
      weather = read.Resource<WeatherState>();
      island = read.Resource<IslandMetadata>();
    }

    if (island.TerrainRevision != ExtractedTerrainRevision) {
      BuildTerrainMesh(simulation.Terrain);
      ExtractedTerrainRevision = island.TerrainRevision;
    }

    var selectedPickingId = ExtractInstances(world, selectedEntity);
    UpdateEnvironment(in clock, in weather, in island, selectedPickingId);

    LastExtractMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
  }

  private uint ExtractInstances(World world, Entity selectedEntity) {
    ClearInstanceState();
    uint nextPickingId = 1;
    uint selectedPickingId = 0;

    using (var scope = _renderQuery!.Read())
    using (var worldRead = world.Read()) {
      foreach (var chunk in scope) {
        var entities = chunk.Entities;
        var poses = chunk.Read<WorldPose>();
        var visuals = chunk.Read<RenderVisual>();

        for (var i = 0; i < entities.Length; i++) {
          var entity = entities[i];
          if (worldRead.Has<NodeDepleted>(entity) &&
              worldRead.IsEnabled<NodeDepleted>(entity)) {
            continue;
          }

          var pickingId = nextPickingId++;
          _pickingEntities.Add(entity);
          var visual = visuals[i];
          var flags = visual.VisualFlags;
          if (entity == selectedEntity) {
            flags |= (uint)VisualFlags.Selected;
            selectedPickingId = pickingId;
          }

          AddEntityInstances(worldRead, entity, in poses[i], in visual, pickingId, flags);
        }
      }
    }

    FlushMeshBuckets();
    return selectedPickingId;
  }

  private void AddEntityInstances(
    ReadScope worldRead,
    Entity entity,
    in WorldPose pose,
    in RenderVisual visual,
    uint pickingId,
    uint flags) {
    if (worldRead.Has<BuildingState>(entity)) {
      var bState = worldRead.Get<BuildingState>(entity);
      if (bState.Phase == BuildingPhase.Constructing) {
        var scaffoldFlags = flags | (uint)VisualFlags.UnderConstruction;
        AddInstance((uint)MeshKind.Scaffold, CreateInstance(in pose, visual with { MeshId = (uint)MeshKind.Scaffold },
          pickingId, scaffoldFlags));
        return;
      }

      if (bState.Phase == BuildingPhase.Upgrading) {
        AddInstance(visual.MeshId, CreateInstance(in pose, in visual, pickingId, flags));
        var scaffoldFlags = flags | (uint)VisualFlags.UnderConstruction;
        AddInstance((uint)MeshKind.Scaffold, CreateInstance(in pose, visual with { MeshId = (uint)MeshKind.Scaffold },
          pickingId, scaffoldFlags));
        return;
      }
    }

    AddInstance(visual.MeshId, CreateInstance(in pose, in visual, pickingId, flags));
  }

  private void AddInstance(uint meshId, RenderInstance instance) {
    var meshIdx = (int)Math.Clamp(meshId, 1u, 64u);
    EnsureBucketCapacity(meshIdx);
    _meshBuckets[meshIdx].Add(instance);
  }

  private void EnsureBucketCapacity(int maxMeshIndex) {
    while (_meshBuckets.Count <= maxMeshIndex) _meshBuckets.Add(new List<RenderInstance>(128));
  }

  private void ClearInstanceState() {
    foreach (var bucket in _meshBuckets) bucket.Clear();

    _instances.Clear();
    _batches.Clear();
    _pickingEntities.Clear();
  }

  private void FlushMeshBuckets() {
    for (var m = 1; m < _meshBuckets.Count; m++) {
      var bucket = _meshBuckets[m];
      if (bucket.Count == 0) {
        continue;
      }

      var first = (uint)_instances.Length;
      foreach (var instance in bucket) _instances.Add(instance);

      _batches.Add(new RenderMeshBatch {
        MeshId = (uint)m,
        FirstInstance = first,
        InstanceCount = (uint)bucket.Count
      });
    }
  }

  private static RenderInstance CreateInstance(
    in WorldPose pose,
    in RenderVisual visual,
    uint pickingId,
    uint flags)
    => new() {
      PosX = pose.X,
      PosY = pose.Y,
      PosZ = pose.Z,
      Yaw = pose.Yaw,
      ScaleX = pose.ScaleX,
      ScaleY = pose.ScaleY,
      ScaleZ = pose.ScaleZ,
      TintRgba = visual.TintRgba,
      MeshId = visual.MeshId,
      MaterialId = visual.MaterialId,
      PickingId = pickingId,
      VisualFlags = flags
    };

  private void BuildTerrainMesh(TerrainGrid terrain) {
    _terrainVertices.Clear();
    _terrainIndices.Clear();

    var w = terrain.Width;
    var h = terrain.Height;
    var cells = terrain.Cells.AsReadOnlySpan();

    for (var gz = 0; gz < h; gz++) {
      for (var gx = 0; gx < w; gx++) _terrainVertices.Add(BuildVertex(terrain, cells, gx, gz, w, h));
    }

    for (var gz = 0; gz < h - 1; gz++) {
      for (var gx = 0; gx < w - 1; gx++) {
        var i00 = (uint)(gz * w + gx);
        var i10 = (uint)(gz * w + gx + 1);
        var i01 = (uint)((gz + 1) * w + gx);
        var i11 = (uint)((gz + 1) * w + gx + 1);
        _terrainIndices.Add(i00);
        _terrainIndices.Add(i01);
        _terrainIndices.Add(i10);
        _terrainIndices.Add(i10);
        _terrainIndices.Add(i01);
        _terrainIndices.Add(i11);
      }
    }
  }

  private static TerrainVertex BuildVertex(
    TerrainGrid terrain,
    ReadOnlySpan<TerrainCell> cells,
    int gx,
    int gz,
    int w,
    int h) {
    var xPrev = Math.Max(0, gx - 1);
    var xNext = Math.Min(w - 1, gx + 1);
    var zPrev = Math.Max(0, gz - 1);
    var zNext = Math.Min(h - 1, gz + 1);
    var cell = cells[gz * w + gx];
    var (wx, wz) = terrain.CellToWorld(gx, gz);

    var nx = cells[gz * w + xPrev].Height - cells[gz * w + xNext].Height;
    var ny = 2f * terrain.CellSize;
    var nz = cells[zPrev * w + gx].Height - cells[zNext * w + gx].Height;
    var len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
    if (len > 1e-5f) {
      nx /= len;
      ny /= len;
      nz /= len;
    }

    return new TerrainVertex {
      PosX = wx,
      PosY = cell.Height,
      PosZ = wz,
      NormalX = nx,
      NormalY = ny,
      NormalZ = nz,
      ColorRgba = BiomeColor(cell.Biome, cell.Moisture),
      TerrainMask = (uint)cell.Biome | (uint)(Math.Clamp(cell.Moisture, 0f, 1f) * 255f) << 8
    };
  }

  private static uint BiomeColor(BiomeKind biome, float moisture) {
    var shade = (int)((moisture - 0.5f) * 20f);

    static byte ClampByte(int v) {
      return (byte)Math.Clamp(v, 0, 255);
    }

    return biome switch {
      BiomeKind.DeepWater => FrontierWorldFactory.PackRgba(26, 68, 108),
      BiomeKind.ShallowWater => FrontierWorldFactory.PackRgba(44, 114, 148),
      BiomeKind.Sand => FrontierWorldFactory.PackRgba(ClampByte(214 + shade), ClampByte(192 + shade), 138),
      BiomeKind.Meadow => FrontierWorldFactory.PackRgba(ClampByte(106 + shade), ClampByte(158 + shade), 78),
      BiomeKind.Forest => FrontierWorldFactory.PackRgba(ClampByte(64 + shade), ClampByte(118 + shade), 62),
      var _ => FrontierWorldFactory.PackRgba(ClampByte(126 + shade), ClampByte(124 + shade), ClampByte(122 + shade))
    };
  }

  private void UpdateEnvironment(
    in SimulationClock clock,
    in WeatherState weather,
    in IslandMetadata island,
    uint selectedPickingId) {
    var angle = (clock.TimeOfDay - 0.25f) * MathF.Tau;
    var sunY = MathF.Sin(angle);
    var sunX = MathF.Cos(angle) * 0.8f;
    var sunZ = -0.45f;
    var dayFactor = Math.Clamp(sunY * 1.6f + 0.25f, 0f, 1f);
    var sunLen = MathF.Sqrt(sunX * sunX + sunY * sunY + sunZ * sunZ);

    _env[0] = new RenderEnvironmentState {
      TimeOfDay = clock.TimeOfDay,
      ElapsedTime = clock.ElapsedSeconds,
      WaterLevel = island.WaterLevel,
      FogDensity = 0.0048f + weather.CloudDensity * 0.003f,
      SunDirX = sunX / sunLen,
      SunDirY = MathF.Max(0.18f, MathF.Abs(sunY)),
      SunDirZ = sunZ / sunLen,
      SunIntensity = 0.25f + dayFactor * 1.15f,
      SunColorR = 0.85f + dayFactor * 0.15f,
      SunColorG = 0.58f + dayFactor * 0.38f,
      SunColorB = 0.45f + dayFactor * 0.45f,
      AmbientIntensity = 0.22f + dayFactor * 0.25f,
      AmbientColorR = 0.25f + dayFactor * 0.35f,
      AmbientColorG = 0.32f + dayFactor * 0.42f,
      AmbientColorB = 0.48f + dayFactor * 0.38f,
      WeatherKind = (uint)weather.Condition,
      FogColorR = 0.08f + dayFactor * 0.45f,
      FogColorG = 0.11f + dayFactor * 0.53f,
      FogColorB = 0.18f + dayFactor * 0.56f,
      SelectedPickingId = selectedPickingId
    };
  }
}
