// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Epidemic;

internal static class Program {
  private static int Main(string[] arguments) {
    if (!EpidemicOptions.TryParse(arguments, out var options, out var error)) {
      Console.Error.WriteLine(error);
      return 1;
    }

    try {
      if (options.IsBenchmark) {
        Benchmark.Execute(options.Days, options.Settings.Seed, Console.Out);
      }
      else {
        EpidemicRun.Execute(options, Console.Out);
      }

      return 0;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
      Console.Error.WriteLine(exception.Message);
      return 1;
    }
  }
}
