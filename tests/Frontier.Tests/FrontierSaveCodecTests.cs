// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Frontier.Simulation;
using Frontier.Simulation.Components;
using Frontier.Simulation.Persistence;

namespace Frontier.Tests;

public sealed class FrontierSaveCodecTests {
  [Fact]
  public void Save_round_trip_preserves_buildings_stockpile_and_occupancy() {
    using var workers = new WorkerPool(0);
    using var sim = new FrontierSimulation(42u, workers);
    var (gx, gz) = FindSpot(sim);
    Assert.True(sim.TryPlaceBuilding(BuildingKind.House, gx, gz));
    for (var i = 0; i < 60; i++) sim.Step(1f / 60f);

    var bytes = sim.ExportSave();
    Assert.True(FrontierSaveCodec.TryDecode(bytes, out var header, out var _, out var decodeError), decodeError);
    Assert.Equal(2u, header.FormatVersion);
    Assert.Equal(42u, header.Seed);
    Assert.Equal(1, header.DayCount);
    Assert.True(header.TimeOfDay > 0f);
    Assert.Equal(12, header.ColonistCount);
    Assert.Equal(1, header.BuildingCount);
    Assert.True(header.SnapshotByteLength > 0);

    using var restored = new FrontierSimulation(999u, workers);
    Assert.True(restored.TryLoadSave(bytes, out var loadError), loadError);
    Assert.Equal(1, restored.GetBuildingCount());
    Assert.False(restored.ValidatePlacement(BuildingKind.Bakery, gx, gz).Valid);
  }

  [Fact]
  public void Invalid_save_payload_preserves_active_colony_atomically() {
    using var workers = new WorkerPool(0);
    using var sim = new FrontierSimulation(42u, workers);
    var bad = "BADDATA!"u8.ToArray();

    Assert.False(sim.TryLoadSave(bad, out var error));
    Assert.False(string.IsNullOrWhiteSpace(error));

    using var read = sim.World.Read();
    Assert.Equal(12, read.Resource<ColonyStockpile>().ColonistCount);
  }

  private static (int X, int Z) FindSpot(FrontierSimulation sim) {
    for (var z = 6; z < sim.Terrain.Height - 6; z++)
      for (var x = 6; x < sim.Terrain.Width - 6; x++)
        if (sim.ValidatePlacement(BuildingKind.House, x, z).Valid) {
          return (x, z);
        }

    throw new InvalidOperationException("No buildable spot found.");
  }
}
