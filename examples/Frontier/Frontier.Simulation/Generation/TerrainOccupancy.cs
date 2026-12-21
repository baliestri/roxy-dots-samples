// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Frontier.Simulation.Components;
using Roxy.Entities.Collections;
using Roxy.Entities.Memory;

namespace Frontier.Simulation.Generation;

public sealed class TerrainOccupancy(int width, int height) : IDisposable {
  private const float MAX_BUILD_SLOPE = 0.55f;
  private NativeArray<byte> _cells = new(width * height, NativeAllocators.Persistent);

  public int Width { get; } = width;
  public int Height { get; } = height;

  public void Dispose() {
    if (_cells.IsCreated) {
      _cells.Dispose();
    }
  }

  public void Rebuild(Roxy.Entities.World world, TerrainGrid terrain) {
    ArgumentNullException.ThrowIfNull(world);
    ArgumentNullException.ThrowIfNull(terrain);

    var dest = _cells.AsSpan();
    var src = terrain.Cells.AsReadOnlySpan();
    for (var i = 0; i < dest.Length; i++) {
      var cell = src[i];
      dest[i] = cell.Walkable == 0 || cell.Slope > MAX_BUILD_SLOPE
        ? (byte)OccupancyFlags.BlockedTerrain
        : (byte)OccupancyFlags.None;
    }

    MarkEntities(world, terrain);
  }

  public bool IsAreaBuildable(int gx, int gz, byte halfExtent, out string reason) {
    var r = (int)halfExtent;
    if (gx - r < 1 ||
        gx + r >= Width - 1 ||
        gz - r < 1 ||
        gz + r >= Height - 1) {
      reason = "Out of island bounds";
      return false;
    }

    var span = _cells.AsReadOnlySpan();
    for (var dz = -r; dz <= r; dz++) {
      for (var dx = -r; dx <= r; dx++) {
        var flags = (OccupancyFlags)span[(gz + dz) * Width + gx + dx];
        if (flags == OccupancyFlags.None) {
          continue;
        }

        reason = flags.HasFlag(OccupancyFlags.BlockedTerrain)
          ? "Uneven terrain or water"
          : "Occupied by existing structure or resource";
        return false;
      }
    }

    reason = "Ready";
    return true;
  }

  public void MarkFootprint(int gx, int gz, byte halfExtent, OccupancyFlags flags) {
    var span = _cells.AsSpan();
    var r = (int)halfExtent;
    for (var dz = -r; dz <= r; dz++) {
      var z = gz + dz;
      if ((uint)z >= (uint)Height) {
        continue;
      }

      for (var dx = -r; dx <= r; dx++) {
        var x = gx + dx;
        if ((uint)x < (uint)Width) {
          span[z * Width + x] |= (byte)flags;
        }
      }
    }
  }

  public void ClearFootprint(int gx, int gz, byte halfExtent, OccupancyFlags flags) {
    var span = _cells.AsSpan();
    var r = (int)halfExtent;
    var mask = (byte)~flags;
    for (var dz = -r; dz <= r; dz++) {
      var z = gz + dz;
      if ((uint)z >= (uint)Height) {
        continue;
      }

      for (var dx = -r; dx <= r; dx++) {
        var x = gx + dx;
        if ((uint)x < (uint)Width) {
          span[z * Width + x] &= mask;
        }
      }
    }
  }

  private void MarkEntities(Roxy.Entities.World world, TerrainGrid terrain) {
    using (var campScope = world.Query().All<CampTag>().Read<WorldPose>().Prepare().Read()) {
      foreach (var chunk in campScope) {
        var poses = chunk.Read<WorldPose>();
        for (var i = 0; i < poses.Length; i++) {
          var (cx, cz) = terrain.WorldToCell(poses[i].X, poses[i].Z);
          MarkFootprint(cx, cz, 2, OccupancyFlags.Camp);
        }
      }
    }

    using (var nodeScope = world.Query().All<ResourceNode>().Read<WorldPose>().Prepare().Read()) {
      foreach (var chunk in nodeScope) {
        var poses = chunk.Read<WorldPose>();
        for (var i = 0; i < poses.Length; i++) {
          var (nx, nz) = terrain.WorldToCell(poses[i].X, poses[i].Z);
          MarkFootprint(nx, nz, 0, OccupancyFlags.ResourceNode);
        }
      }
    }

    using (var buildingScope = world.Query().All<BuildingTag>().Read<BuildingState>().Prepare().Read()) {
      foreach (var chunk in buildingScope) {
        var states = chunk.Read<BuildingState>();
        for (var i = 0; i < states.Length; i++)
          MarkFootprint(states[i].GridX, states[i].GridZ, states[i].HalfExtentCells, OccupancyFlags.Building);
      }
    }
  }
}
