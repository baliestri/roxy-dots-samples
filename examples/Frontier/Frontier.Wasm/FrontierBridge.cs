// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text;
using Frontier.Bridge;

namespace Frontier.Wasm;

[SupportedOSPlatform("browser")]
[SuppressMessage("ReSharper", "UnusedType.Global",
  Justification = "Methods on FrontierBridge are invoked from JavaScript via [JSExport].")]
[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "JSExport requires methods to remain accessible to the generated JS interop marshaler.")]
internal static partial class FrontierBridge {
  private readonly static ArrayBufferWriter<byte> _jsonBuffer = new(4096);
  private static FrontierHost? _host;

  [JSExport]
  internal static void Initialize(int seed) {
    _host?.Dispose();
    _host = new FrontierHost(unchecked((uint)seed));
  }

  [JSExport]
  internal static void Step(float dt)
    => _host?.StepAndExtract(dt);

  [JSExport]
  internal static void SetTimeControl(bool paused, int speedMultiplier)
    => _host?.SetTimeControl(paused, speedMultiplier);

  [JSExport]
  internal static void RegenerateIsland(int seed)
    => _host?.Regenerate(unchecked((uint)seed));

  [JSExport]
  internal static void SelectByPickingId(int pickingId)
    => _host?.SelectByPickingId(unchecked((uint)pickingId));

  [JSExport]
  internal static string GetBuildingCatalogJson() {
    if (_host is null) {
      return "[]";
    }

    _jsonBuffer.Clear();
    _host.WriteBuildingCatalogJson(_jsonBuffer);
    return Encoding.UTF8.GetString(_jsonBuffer.WrittenSpan);
  }

  [JSExport]
  internal static string ValidatePlacementJson(int kind, int gx, int gz) {
    if (_host is null) {
      return "{\"valid\":false,\"reason\":\"Host not initialized\",\"worldX\":0,\"worldY\":0,\"worldZ\":0}";
    }

    _jsonBuffer.Clear();
    _host.WritePlacementValidationJson(_jsonBuffer, kind, gx, gz);
    return Encoding.UTF8.GetString(_jsonBuffer.WrittenSpan);
  }

  [JSExport]
  internal static bool PlaceBuilding(int kind, int gx, int gz)
    => _host is not null && _host.TryPlaceBuilding(kind, gx, gz);

  [JSExport]
  internal static bool UpgradeSelectedBuilding()
    => _host is not null && _host.TryUpgradeSelectedBuilding();

  [JSExport]
  internal static bool DemolishSelectedBuilding()
    => _host is not null && _host.TryDemolishSelectedBuilding();

  [JSExport]
  internal static byte[] ExportSaveBytes()
    => _host is null ? [] : _host.ExportSave();

  [JSExport]
  internal static string ImportSaveBytes(byte[] data) {
    if (_host is null) {
      return "Host not initialized";
    }

    return _host.TryLoadSave(data, out var error) ? string.Empty : error;
  }

  [JSExport]
  internal static int GetTerrainRevision()
    => _host is null ? 0 : unchecked((int)_host.GetTerrainRevision());

  [JSExport]
  internal static int GetTerrainVertexCount()
    => _host?.GetTerrainVertexCount() ?? 0;

  [JSExport]
  internal static int GetTerrainIndexCount()
    => _host?.GetTerrainIndexCount() ?? 0;

  [JSExport]
  internal static int GetInstanceCount()
    => _host?.GetInstanceCount() ?? 0;

  [JSExport]
  internal static int GetBatchCount()
    => _host?.GetBatchCount() ?? 0;

  [JSExport]
  internal static int GetTerrainVertexAddress()
    => _host is null ? 0 : PointerOf(_host.GetTerrainVertexBytes());

  [JSExport]
  internal static int GetTerrainIndexAddress()
    => _host is null ? 0 : PointerOf(_host.GetTerrainIndexBytes());

  [JSExport]
  internal static int GetInstanceBufferAddress()
    => _host is null ? 0 : PointerOf(_host.GetInstanceBytes());

  [JSExport]
  internal static int GetBatchBufferAddress()
    => _host is null ? 0 : PointerOf(_host.GetBatchBytes());

  [JSExport]
  internal static int GetEnvironmentStateAddress()
    => _host is null ? 0 : PointerOf(_host.GetEnvironmentBytes());

  [JSExport]
  internal static string GetHudSnapshotJson() {
    if (_host is null) {
      return "{}";
    }

    _jsonBuffer.Clear();
    _host.WriteHudSnapshotJson(_jsonBuffer);
    return Encoding.UTF8.GetString(_jsonBuffer.WrittenSpan);
  }

  [JSExport]
  internal static string GetTelemetryJson() {
    if (_host is null) {
      return "{}";
    }

    _jsonBuffer.Clear();
    _host.WriteTelemetryJson(_jsonBuffer);
    return Encoding.UTF8.GetString(_jsonBuffer.WrittenSpan);
  }

  [JSExport]
  internal static void Shutdown() {
    _host?.Dispose();
    _host = null;
  }

  private static unsafe int PointerOf(ReadOnlySpan<byte> bytes)
    => bytes.IsEmpty ? 0 : (int)(nuint)Unsafe.AsPointer(ref MemoryMarshal.GetReference(bytes));
}
