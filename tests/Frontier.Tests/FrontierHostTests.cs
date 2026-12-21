// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using System.Text.Json;
using Frontier.Bridge;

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
}
