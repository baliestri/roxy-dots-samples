// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Frontier.Bridge;

namespace Frontier.Wasm;

internal static class Program {
  private static int Main(string[] args) {
    if (args.Length > 0 &&
        string.Equals(args[0], "--smoke", StringComparison.Ordinal)) {
      return RunSmoke();
    }

    return 0;
  }

  private static int RunSmoke() {
    using var host = new FrontierHost();
    for (var i = 0; i < 60; i++) host.StepAndExtract(1f / 60f);

    if (host.GetInstanceCount() < 12 ||
        host.GetTerrainVertexCount() <= 0) {
      Console.Error.WriteLine("Frontier.Wasm smoke failed: missing render output.");
      return 1;
    }

    Console.WriteLine(
      $"Frontier.Wasm smoke passed (instances={host.GetInstanceCount()}, vertices={host.GetTerrainVertexCount()}).");
    return 0;
  }
}
