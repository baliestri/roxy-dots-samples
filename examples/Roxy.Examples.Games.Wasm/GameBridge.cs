// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using Roxy.Examples.Games.Core;

namespace Roxy.Examples.Games.Wasm;

[SupportedOSPlatform("browser")]
[SuppressMessage("ReSharper", "UnusedType.Global",
  Justification = "Methods on GameBridge are invoked from browser JavaScript via [JSExport].")]
[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "JSExport requires methods to remain accessible to the generated JS interop marshaler.")]
internal static partial class GameBridge {
  private readonly static ArrayBufferWriter<byte> _jsonBuffer = new(4096);
  private static GameHost? _host;

  [JSExport]
  internal static void Initialize() {
    _host?.Dispose();
    _host = GameCatalog.CreateHost();
  }

  [JSExport]
  internal static bool SelectGame(string id)
    => _host is not null && _host.SelectGame(id);

  [JSExport]
  internal static void SetPaused(bool paused) {
    if (_host is not null) {
      _host.IsPaused = paused;
    }
  }

  [JSExport]
  internal static void TriggerAction(int action, int argument)
    => _host?.TriggerAction((GameAction)action, argument);

  [JSExport]
  internal static void Step(float dt, float moveX, float moveY, bool actionPrimary, bool actionSecondary, float ptrX,
    float ptrY, bool ptrDown, bool ptrJustPressed, bool ptrJustReleased, int toolIndex) {
    if (_host is null) {
      return;
    }

    var input = new InputFrame {
      MoveX = moveX,
      MoveY = moveY,
      ActionPrimary = actionPrimary,
      ActionSecondary = actionSecondary,
      PointerX = ptrX,
      PointerY = ptrY,
      PointerDown = ptrDown,
      PointerJustPressed = ptrJustPressed,
      PointerJustReleased = ptrJustReleased,
      ToolIndex = toolIndex
    };

    _host.StepAndRender(in input, dt);
  }

  [JSExport]
  internal static unsafe int GetRenderBufferAddress() {
    if (_host is null) {
      return 0;
    }

    var bytes = _host.GetRenderBytes();
    if (bytes.IsEmpty) {
      return 0;
    }

    return (int)(nuint)Unsafe.AsPointer(ref MemoryMarshal.GetReference(bytes));
  }

  [JSExport]
  internal static int GetRenderCommandCount()
    => _host?.GetRenderCommandCount() ?? 0;

  [JSExport]
  internal static string GetCatalogJson() {
    if (_host is null) {
      return "[]";
    }

    _jsonBuffer.Clear();
    using (var writer = new Utf8JsonWriter(_jsonBuffer)) {
      writer.WriteStartArray();
      foreach (var item in _host.Catalog) {
        writer.WriteStartObject();
        writer.WriteString("id", item.Id);
        writer.WriteString("title", item.Title);
        writer.WriteString("genre", item.Genre);
        writer.WriteString("summary", item.Summary);
        writer.WriteString("controlsHint", item.ControlsHint);
        writer.WriteStartArray("featureBadges");
        foreach (var badge in item.FeatureBadges) writer.WriteStringValue(badge);

        writer.WriteEndArray();
        writer.WriteStartArray("actions");
        foreach (var action in item.Actions) {
          writer.WriteStartObject();
          writer.WriteNumber("action", (int)action.Action);
          writer.WriteString("label", action.Label);
          writer.WriteNumber("argument", action.Argument);
          writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
      }

      writer.WriteEndArray();
    }

    return Encoding.UTF8.GetString(_jsonBuffer.WrittenSpan);
  }

  [JSExport]
  internal static string GetMetricsJson() {
    if (_host is null) {
      return "{}";
    }

    var metrics = _host.GetMetrics();
    _jsonBuffer.Clear();
    using (var writer = new Utf8JsonWriter(_jsonBuffer)) {
      writer.WriteStartObject();
      writer.WriteString("activeGameId", _host.ActiveGameId);
      writer.WriteBoolean("paused", _host.IsPaused);
      writer.WriteNumber("entityCount", metrics.EntityCount);
      writer.WriteNumber("archetypeCount", metrics.ArchetypeCount);
      writer.WriteNumber("chunkCount", metrics.ChunkCount);
      writer.WriteNumber("nativeAllocatedBytes", metrics.NativeAllocatedBytes);
      writer.WriteNumber("commandsPending", metrics.CommandsPending);
      writer.WriteNumber("totalCommandsApplied", metrics.TotalCommandsApplied);
      writer.WriteNumber("lastSnapshotBytes", metrics.LastSnapshotBytes);
      writer.WriteNumber("workers", metrics.Workers);
      writer.WriteBoolean("multithreadingSupported", metrics.MultithreadingSupported);
      writer.WriteNumber("stepDurationMs", metrics.StepDurationMs);
      writer.WriteNumber("score", metrics.Score);
      writer.WriteString("status", metrics.Status);
      writer.WriteString("detail", metrics.Detail);
      writer.WriteEndObject();
    }

    return Encoding.UTF8.GetString(_jsonBuffer.WrittenSpan);
  }

  [JSExport]
  internal static void Shutdown() {
    _host?.Dispose();
    _host = null;
  }
}
