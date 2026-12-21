// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using System.Runtime.InteropServices;
using System.Text.Json;
using Frontier.Bridge;
using Frontier.Rendering;
using Frontier.Simulation.Components;

namespace Frontier.Tests;

public sealed class FrontierHostTests {
  [Fact]
  public void Frontier_host_steps_selects_and_serializes_hud_and_telemetry_json() {
    using var host = new FrontierHost();
    host.StepAndExtract(1f / 60f);

    Assert.True(host.GetInstanceCount() >= 12);
    Assert.True(host.GetTerrainVertexCount() > 0);
    Assert.True(host.GetTerrainIndexCount() > 0);
    Assert.True(host.GetBatchCount() > 0);
    Assert.True(host.GetTerrainRevision() >= 1u);

    host.SelectByPickingId(1u);
    host.SetTimeControl(false, 2);
    host.Regenerate(99u);
    Assert.Equal(2u, host.GetTerrainRevision());

    var hudBuffer = new ArrayBufferWriter<byte>(1024);
    host.WriteHudSnapshotJson(hudBuffer);
    using var hudDoc = JsonDocument.Parse(hudBuffer.WrittenMemory);
    Assert.Equal(12, hudDoc.RootElement.GetProperty("colonists").GetInt32());
    Assert.True(hudDoc.RootElement.TryGetProperty("selected", out var _));

    var telemetryBuffer = new ArrayBufferWriter<byte>(1024);
    host.WriteTelemetryJson(telemetryBuffer);
    using var telDoc = JsonDocument.Parse(telemetryBuffer.WrittenMemory);
    Assert.True(telDoc.RootElement.GetProperty("entityCount").GetUInt32() > 12u);
    Assert.True(telDoc.RootElement.GetProperty("chunkCount").GetInt32() > 0);
  }

  [Fact]
  public void Host_exposes_catalog_placement_inspector_and_save_load() {
    using var host = new FrontierHost();

    var catBuffer = new ArrayBufferWriter<byte>(4096);
    host.WriteBuildingCatalogJson(catBuffer);
    using var catDoc = JsonDocument.Parse(catBuffer.WrittenMemory);
    Assert.Equal(6, catDoc.RootElement.GetArrayLength());

    var (gx, gz) = FindBuildableNearCamp(host);
    Assert.True(host.ValidatePlacement(BuildingKind.House, gx, gz).Valid);
    Assert.True(host.TryPlaceBuilding(BuildingKind.House, gx, gz));

    var buildingPickingId = FindScaffoldPickingId(host);
    Assert.NotEqual(0u, buildingPickingId);
    host.SelectByPickingId(buildingPickingId);

    var hudBuffer = new ArrayBufferWriter<byte>(2048);
    host.WriteHudSnapshotJson(hudBuffer);
    using (var hud = JsonDocument.Parse(hudBuffer.WrittenMemory)) {
      var selected = hud.RootElement.GetProperty("selected");
      Assert.Equal("Building", selected.GetProperty("kind").GetString());
      Assert.Equal(1, selected.GetProperty("level").GetInt32());
      Assert.True(selected.GetProperty("canDemolish").GetBoolean());
    }

    var saveBytes = host.ExportSave();
    host.Regenerate(999u);
    Assert.Equal(0, host.Simulation.GetBuildingCount());

    Assert.True(host.TryLoadSave(saveBytes, out var error), error);
    Assert.Equal(1, host.Simulation.GetBuildingCount());
  }

  private static uint FindScaffoldPickingId(FrontierHost host) {
    var instances = MemoryMarshal.Cast<byte, RenderInstance>(host.GetInstanceBytes());
    for (var i = 0; i < instances.Length; i++)
      if (instances[i].MeshId == (uint)MeshKind.Scaffold) {
        return instances[i].PickingId;
      }

    return 0u;
  }

  private static (int X, int Z) FindBuildableNearCamp(FrontierHost host) {
    ColonyStockpile s;
    using (var read = host.Simulation.World.Read()) {
      s = read.Resource<ColonyStockpile>();
    }

    var (cx, cz) = host.Simulation.Terrain.WorldToCell(s.CampX, s.CampZ);
    var bestDist = int.MaxValue;
    var best = (0, 0);
    for (var z = 8; z < host.Simulation.Terrain.Height - 8; z++)
      for (var x = 8; x < host.Simulation.Terrain.Width - 8; x++)
        if (host.ValidatePlacement(BuildingKind.House, x, z).Valid) {
          var d = (x - cx) * (x - cx) + (z - cz) * (z - cz);
          if (d < bestDist) {
            bestDist = d;
            best = (x, z);
          }
        }

    return best;
  }
}
