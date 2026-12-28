// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Benchmark;
using DeviceFleet.Service;
using Microsoft.Extensions.Options;

namespace DeviceFleet;

internal static class Program {
  private static async Task<int> Main(string[] arguments) {
    try {
      if (BenchmarkArguments.IsBenchmark(arguments)) {
        FleetBenchmark.Execute(BenchmarkArguments.ParseRounds(arguments), Console.Out);
        return 0;
      }

      var app = FleetService.Create(arguments);
      await using var disposal = app.ConfigureAwait(false);

      // Opens the fleet, so that a wrong option or snapshot is reported before anything starts.
      var loop = app.Services.GetRequiredService<FleetLoop>();
      await app.RunAsync().ConfigureAwait(false);
      return loop.HasFinished ? 0 : 1;
    }
    catch (Exception exception) when (exception is FormatException or OptionsValidationException
                                        or InvalidDataException or InvalidOperationException or IOException
                                        or UnauthorizedAccessException) {
      await Console.Error.WriteLineAsync(exception.Message).ConfigureAwait(false);
      return 1;
    }
  }
}
