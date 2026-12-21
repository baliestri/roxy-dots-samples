// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Frontier.Simulation.Generation;

namespace Frontier.Tests;

public sealed class IslandGeneratorTests {
  [Fact]
  public void Island_generator_is_deterministic_for_identical_seeds() {
    using var workers = new WorkerPool(2);
    var a = IslandGenerator.Generate(42u, workers);
    var b = IslandGenerator.Generate(42u, workers);
    using var gridA = a.Grid;
    using var gridB = b.Grid;

    Assert.Equal(a.CampOrigin, b.CampOrigin);
    Assert.Equal(gridA.Cells.Length, gridB.Cells.Length);
    var spanA = gridA.Cells.AsReadOnlySpan();
    var spanB = gridB.Cells.AsReadOnlySpan();
    for (var i = 0; i < spanA.Length; i++) Assert.Equal(spanA[i], spanB[i]);
  }

  [Fact]
  public void Island_generator_produces_water_coast_biomes_and_walkable_camp_plateau() {
    using var workers = new WorkerPool(0);
    var result = IslandGenerator.Generate(1337u, workers);
    using var grid = result.Grid;

    var span = grid.Cells.AsReadOnlySpan();
    var waterCount = 0;
    var landCount = 0;
    for (var i = 0; i < span.Length; i++)
      if (span[i].Biome is BiomeKind.DeepWater or BiomeKind.ShallowWater) {
        waterCount++;
      }
      else {
        landCount++;
      }

    Assert.True(waterCount > 1000, "Island perimeter must contain water.");
    Assert.True(landCount > 1000, "Island must contain habitable land.");
    Assert.True(grid.IsWalkable(result.CampOrigin.X, result.CampOrigin.Z));
    Assert.True(result.CampOrigin.Y > result.Metadata.WaterLevel);
  }
}
