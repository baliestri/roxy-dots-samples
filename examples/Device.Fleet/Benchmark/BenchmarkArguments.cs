// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Globalization;

namespace DeviceFleet.Benchmark;

/// <summary>Reads the arguments of the benchmark.</summary>
public static class BenchmarkArguments {
  private const string BENCHMARK = "--benchmark";
  private const string ROUNDS = "--rounds=";

  public static bool IsBenchmark(IEnumerable<string> arguments)
    => arguments.Contains(BENCHMARK, StringComparer.Ordinal);

  /// <summary>Returns how many times to measure each case, 20 by default.</summary>
  /// <exception cref="FormatException">An argument is unknown, or the count is not from 1 to 10,000.</exception>
  public static int ParseRounds(IEnumerable<string> arguments) {
    var rounds = 20;
    foreach (var argument in arguments.Where(argument => !string.Equals(argument, BENCHMARK, StringComparison.Ordinal)))
      if (!argument.StartsWith(ROUNDS, StringComparison.Ordinal) ||
          !int.TryParse(argument.AsSpan(ROUNDS.Length), NumberStyles.None, CultureInfo.InvariantCulture,
            out rounds) ||
          rounds is < 1 or > 10_000) {
        throw new FormatException(
          $"Unknown or invalid argument '{argument}'. The benchmark takes only '{ROUNDS}<count>'.");
      }

    return rounds;
  }
}
