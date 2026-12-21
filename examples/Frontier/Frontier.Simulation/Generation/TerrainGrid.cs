// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Entities.Collections;
using Roxy.Entities.Memory;

namespace Frontier.Simulation.Generation;

public sealed class TerrainGrid(int width, int height, float cellSize, float waterLevel) : IDisposable {
  private NativeArray<TerrainCell> _cells = new(width * height, NativeAllocators.Persistent);

  public int Width { get; } = width;
  public int Height { get; } = height;
  public float CellSize { get; } = cellSize;

  public NativeArray<TerrainCell> Cells => _cells;

  public void Dispose() {
    if (_cells.IsCreated) {
      _cells.Dispose();
    }
  }

  public (float X, float Z) CellToWorld(int gx, int gz) {
    var halfW = (Width - 1) * CellSize * 0.5f;
    var halfH = (Height - 1) * CellSize * 0.5f;
    return (gx * CellSize - halfW, gz * CellSize - halfH);
  }

  public (int X, int Z) WorldToCell(float worldX, float worldZ) {
    var (fx, fz) = WorldToGrid(worldX, worldZ);
    return ((int)MathF.Round(fx), (int)MathF.Round(fz));
  }

  public float SampleHeight(float worldX, float worldZ) {
    var (fx, fz) = WorldToGrid(worldX, worldZ);
    var x0 = Math.Clamp((int)MathF.Floor(fx), 0, Width - 2);
    var z0 = Math.Clamp((int)MathF.Floor(fz), 0, Height - 2);
    var tx = Math.Clamp(fx - x0, 0f, 1f);
    var tz = Math.Clamp(fz - z0, 0f, 1f);

    var span = _cells.AsReadOnlySpan();
    var h00 = span[z0 * Width + x0].Height;
    var h10 = span[z0 * Width + x0 + 1].Height;
    var h01 = span[(z0 + 1) * Width + x0].Height;
    var h11 = span[(z0 + 1) * Width + x0 + 1].Height;

    var hx0 = h00 + (h10 - h00) * tx;
    var hx1 = h01 + (h11 - h01) * tx;
    return hx0 + (hx1 - hx0) * tz;
  }

  public bool IsWalkable(float worldX, float worldZ) {
    var (fx, fz) = WorldToGrid(worldX, worldZ);
    var gx = (int)MathF.Round(fx);
    var gz = (int)MathF.Round(fz);
    if (gx < 1 ||
        gx >= Width - 1 ||
        gz < 1 ||
        gz >= Height - 1) {
      return false;
    }

    var cell = _cells.AsReadOnlySpan()[gz * Width + gx];
    return cell.Walkable != 0 && cell.Height >= waterLevel;
  }

  private (float Fx, float Fz) WorldToGrid(float worldX, float worldZ) {
    var halfW = (Width - 1) * CellSize * 0.5f;
    var halfH = (Height - 1) * CellSize * 0.5f;
    return ((worldX + halfW) / CellSize, (worldZ + halfH) / CellSize);
  }
}
