// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using Roxy.Entities.Collections;

namespace Frontier.Simulation.Generation;

public static class IslandGenerator {
  private const int DEFAULT_SIZE = 128;
  private const float DEFAULT_CELL_SIZE = 1.5f;
  private const float DEFAULT_WATER_LEVEL = 0f;

  public static (TerrainGrid Grid, IslandMetadata Metadata, (float X, float Y, float Z) CampOrigin) Generate(
    uint seed,
    WorkerPool workers,
    int width = DEFAULT_SIZE,
    int height = DEFAULT_SIZE,
    float cellSize = DEFAULT_CELL_SIZE,
    uint revision = 1u) {
    var (grid, metadata) = GenerateTerrain(seed, workers, width, height, cellSize, revision);
    var campOrigin = SelectCampOrigin(grid);
    return (grid, metadata, campOrigin);
  }

  public static (TerrainGrid Grid, IslandMetadata Metadata) GenerateTerrain(
    uint seed,
    WorkerPool workers,
    int width = DEFAULT_SIZE,
    int height = DEFAULT_SIZE,
    float cellSize = DEFAULT_CELL_SIZE,
    uint revision = 1u) {
    ArgumentNullException.ThrowIfNull(workers);

    var grid = new TerrainGrid(width, height, cellSize, DEFAULT_WATER_LEVEL);
    var cells = grid.Cells;

    var heightJob = new ElevationJob(cells, width, height, seed);
    var handle = heightJob.Schedule(workers, cells.Length, 512);
    handle.Complete();

    ComputeSlopesAndBiomes(cells.AsSpan(), width, height, DEFAULT_WATER_LEVEL);

    var metadata = new IslandMetadata {
      Seed = seed,
      Width = width,
      Height = height,
      CellSize = cellSize,
      WaterLevel = DEFAULT_WATER_LEVEL,
      TerrainRevision = revision
    };

    return (grid, metadata);
  }

  private static void ComputeSlopesAndBiomes(Span<TerrainCell> cells, int width, int height, float waterLevel) {
    for (var z = 0; z < height; z++) {
      var zPrev = Math.Max(0, z - 1);
      var zNext = Math.Min(height - 1, z + 1);
      for (var x = 0; x < width; x++) {
        var xPrev = Math.Max(0, x - 1);
        var xNext = Math.Min(width - 1, x + 1);
        ref var cell = ref cells[z * width + x];

        var dx = MathF.Abs(cells[z * width + xNext].Height - cells[z * width + xPrev].Height) * 0.5f;
        var dz = MathF.Abs(cells[zNext * width + x].Height - cells[zPrev * width + x].Height) * 0.5f;
        var slope = MathF.Sqrt(dx * dx + dz * dz);
        cell.Slope = slope;

        var h = cell.Height;
        if (h < waterLevel - 0.8f) {
          cell.Biome = BiomeKind.DeepWater;
          cell.Walkable = 0;
        }
        else if (h < waterLevel) {
          cell.Biome = BiomeKind.ShallowWater;
          cell.Walkable = 0;
        }
        else if (h < waterLevel + 0.55f) {
          cell.Biome = BiomeKind.Sand;
          cell.Walkable = (byte)(slope < 0.75f ? 1 : 0);
        }
        else if (h > 4.6f ||
                 slope > 0.72f) {
          cell.Biome = BiomeKind.HighlandRock;
          cell.Walkable = (byte)(slope < 0.8f ? 1 : 0);
        }
        else if (cell.Moisture > 0.52f &&
                 h > 1.0f) {
          cell.Biome = BiomeKind.Forest;
          cell.Walkable = 1;
        }
        else {
          cell.Biome = BiomeKind.Meadow;
          cell.Walkable = 1;
        }
      }
    }
  }

  private static (float X, float Y, float Z) SelectCampOrigin(TerrainGrid grid) {
    var span = grid.Cells.AsReadOnlySpan();
    var cx = grid.Width / 2;
    var cz = grid.Height / 2;
    var bestX = cx;
    var bestZ = cz;
    var bestScore = float.MaxValue;

    for (var z = 8; z < grid.Height - 8; z++) {
      for (var x = 8; x < grid.Width - 8; x++) {
        var cell = span[z * grid.Width + x];
        if (cell.Walkable == 0 ||
            cell.Biome is not (BiomeKind.Meadow or BiomeKind.Forest)) {
          continue;
        }

        var dist = MathF.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
        var score = dist + cell.Slope * 25f + MathF.Abs(cell.Height - 1.6f) * 3f;
        if (score < bestScore) {
          bestScore = score;
          bestX = x;
          bestZ = z;
        }
      }
    }

    var (wx, wz) = grid.CellToWorld(bestX, bestZ);
    var wy = grid.SampleHeight(wx, wz);
    return (wx, wy, wz);
  }

  [StructLayout(LayoutKind.Auto)]
  private readonly struct ElevationJob(NativeArray<TerrainCell> cells, int width, int height, uint seed)
    : IJobParallelForBatch {
    public void Execute(int startIndex, int count) {
      var span = cells.AsSpan();
      var invW = 1f / width;
      var invH = 1f / height;
      var end = startIndex + count;

      for (var i = startIndex; i < end; i++) {
        var gx = i % width;
        var gz = i / width;

        var nx = gx * invW * 2f - 1f;
        var nz = gz * invH * 2f - 1f;
        var radial = MathF.Sqrt(nx * nx + nz * nz);
        var falloff = MathF.Max(0f, 1f - MathF.Pow(radial * 1.06f, 2.2f));

        var warpX = (Noise2D.Fbm(gx * 0.035f, gz * 0.035f, seed + 17u, 2) - 0.5f) * 14f;
        var warpZ = (Noise2D.Fbm(gx * 0.035f, gz * 0.035f, seed + 53u, 2) - 0.5f) * 14f;

        var baseNoise = Noise2D.Fbm((gx + warpX) * 0.042f, (gz + warpZ) * 0.042f, seed);
        var ridge = 1f - MathF.Abs(Noise2D.Fbm(gx * 0.06f, gz * 0.06f, seed + 97u, 3) * 2f - 1f);
        var heightValue = (baseNoise * 0.72f + ridge * 0.28f) * 9.5f * falloff - 1.85f;

        var moisture = Noise2D.Fbm(gx * 0.048f, gz * 0.048f, seed + 313u, 3);
        span[i] = new TerrainCell {
          Height = heightValue,
          Moisture = moisture
        };
      }
    }
  }
}
