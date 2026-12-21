// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Examples.Games.Core;

namespace Roxy.Examples.Games.Wasm;

internal static class Program {
  private static int Main(string[] args) {
    if (args.Length > 0 &&
        string.Equals(args[0], "--smoke", StringComparison.Ordinal)) {
      return RunHeadlessSmoke();
    }

    return 0;
  }

  private static int RunHeadlessSmoke() {
    try {
      using var host = GameCatalog.CreateHost();
      if (host.Catalog.Count != 6) {
        throw new InvalidOperationException($"Expected 6 mini-games, found {host.Catalog.Count}.");
      }

      foreach (var entry in host.Catalog) {
        if (!host.SelectGame(entry.Id)) {
          throw new InvalidOperationException($"Failed to select '{entry.Id}'.");
        }

        var input = new InputFrame {
          MoveX = 0.7f,
          MoveY = -0.3f,
          ActionPrimary = true,
          PointerX = 240f,
          PointerY = 180f,
          PointerJustPressed = true
        };

        for (var i = 0; i < 20; i++) {
          host.StepAndRender(in input, 1f / 60f);
          input.PointerJustPressed = false;
        }

        if (entry.Actions.Count > 0) {
          host.TriggerAction(entry.Actions[0].Action, entry.Actions[0].Argument);
          host.StepAndRender(in input, 1f / 60f);
        }

        if (host.LastError is not null ||
            host.GetRenderCommandCount() <= 0) {
          throw new InvalidOperationException(
            $"Smoke failed on '{entry.Id}': {host.LastError ?? "empty render buffer"}");
        }
      }

      Console.WriteLine("Roxy.Examples.Games.Wasm headless smoke passed across all 6 mini-games.");
      return 0;
    }
    catch (Exception exception) {
      Console.Error.WriteLine(exception);
      return 1;
    }
  }
}
