// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using System.Globalization;
using System.Text;
using Frontier.Bridge;
using Frontier.Simulation.World;
using Roxy.Entities.Serialization;

namespace Frontier.Cli;

internal static class Program {
  private static int Main(string[] args) {
    var seed = 42u;
    var ticks = 600;
    var verifySnapshot = false;
    string? loadPath = null;
    string? savePath = null;

    for (var i = 0; i < args.Length; i++)
      if (string.Equals(args[i], "--seed", StringComparison.Ordinal) &&
          i + 1 < args.Length &&
          uint.TryParse(args[i + 1], CultureInfo.InvariantCulture, out var parsedSeed)) {
        seed = parsedSeed;
        i++;
      }
      else if (string.Equals(args[i], "--ticks", StringComparison.Ordinal) &&
               i + 1 < args.Length &&
               int.TryParse(args[i + 1], CultureInfo.InvariantCulture, out var parsedTicks)) {
        ticks = Math.Max(1, parsedTicks);
        i++;
      }
      else if (string.Equals(args[i], "--load", StringComparison.Ordinal) &&
               i + 1 < args.Length) {
        loadPath = args[++i];
      }
      else if (string.Equals(args[i], "--save", StringComparison.Ordinal) &&
               i + 1 < args.Length) {
        savePath = args[++i];
      }
      else if (string.Equals(args[i], "--verify-snapshot", StringComparison.Ordinal)) {
        verifySnapshot = true;
      }

    using var host = new FrontierHost(seed);
    if (!string.IsNullOrEmpty(loadPath)) {
      var saveBytes = File.ReadAllBytes(loadPath);
      if (!host.TryLoadSave(saveBytes, out var error)) {
        Console.Error.WriteLine($"Failed to load '{loadPath}': {error}");
        return 1;
      }

      Console.WriteLine($"Loaded save '{loadPath}' ({saveBytes.Length} bytes).");
    }

    for (var i = 0; i < ticks; i++) host.StepAndExtract(1f / 60f);

    WriteDiagnostics(host, verifySnapshot);

    if (!string.IsNullOrEmpty(savePath)) {
      var outBytes = host.ExportSave();
      File.WriteAllBytes(savePath, outBytes);
      Console.WriteLine($"Saved '{savePath}' ({outBytes.Length} bytes).");
    }

    return 0;
  }

  private static void WriteDiagnostics(FrontierHost host, bool verifySnapshot) {
    var hudBuffer = new ArrayBufferWriter<byte>(1024);
    host.WriteHudSnapshotJson(hudBuffer);

    var telBuffer = new ArrayBufferWriter<byte>(1024);
    host.WriteTelemetryJson(telBuffer);

    Console.WriteLine($"HUD: {Encoding.UTF8.GetString(hudBuffer.WrittenSpan)}");
    Console.WriteLine($"Telemetry: {Encoding.UTF8.GetString(telBuffer.WrittenSpan)}");

    if (verifySnapshot) {
      var runtime = FrontierWorldFactory.BuildRuntime(host.Simulation.Workers);
      var snapshot = new ArrayBufferWriter<byte>(8192);
      WorldSnapshot.Write(host.Simulation.World, snapshot, new SnapshotOptions { IncludeResources = true });
      using var restored = runtime.CreateWorld();
      WorldSnapshot.Read(restored, snapshot.WrittenSpan, new SnapshotOptions { IncludeResources = true });
      Console.WriteLine(
        $"Snapshot verified: {snapshot.WrittenCount} bytes, entities={restored.GetStatistics().EntityCount}.");
    }
  }
}
