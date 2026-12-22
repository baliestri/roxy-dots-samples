// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Globalization;

namespace CrowdSample.Measurement;

/// <summary>How many frames the benchmark ignores and measures for each combination.</summary>
public sealed record BenchmarkOptions(int WarmUpFrames, int MeasuredFrames) {
  private const string FRAMES = "--frames=";

  /// <summary>Reads the arguments after <c>--</c>. Returns null when they do not ask for the benchmark.</summary>
  /// <exception cref="ArgumentException">An argument is unknown, or the frame count is not a positive number.</exception>
  public static BenchmarkOptions? Parse(IEnumerable<string> arguments) {
    var isBenchmark = false;
    var frames = 600;
    foreach (var argument in arguments)
      if (string.Equals(argument, "--benchmark", StringComparison.Ordinal)) {
        isBenchmark = true;
      }
      else if (!argument.StartsWith(FRAMES, StringComparison.Ordinal) ||
               !int.TryParse(argument.AsSpan(FRAMES.Length), NumberStyles.None, CultureInfo.InvariantCulture,
                 out frames) ||
               frames < 1) {
        throw new ArgumentException($"Unknown or invalid argument '{argument}'.", nameof(arguments));
      }

    return isBenchmark ? new BenchmarkOptions(Math.Max(1, frames / 5), frames) : null;
  }
}
