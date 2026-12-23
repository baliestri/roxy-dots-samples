// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Globalization;
using System.Text;

namespace CrowdSample.Measurement;

/// <summary>Formats the results as Markdown, ready for the README.</summary>
public static class BenchmarkReport {
  /// <param name="environment">What the results were measured on.</param>
  /// <param name="work">What the last column timed, such as <c>Copy</c>.</param>
  /// <param name="results">The rows, in order.</param>
  public static string Format(string environment, string work, IEnumerable<BenchmarkResult> results) {
    var text = new StringBuilder();
    text.Append(environment).Append("\n\n");
    text.Append(CultureInfo.InvariantCulture,
      $"| Entities | Mode | Frame median (ms) | Frame p95 (ms) | {work} median (ms) |\n");
    text.Append("| ---: | --- | ---: | ---: | ---: |\n");
    foreach (var result in results)
      text.Append(CultureInfo.InvariantCulture,
        $"| {result.Count:N0} | {result.Mode} | {result.FrameMedian:F2} | {result.Frame95:F2} | {result.WorkMedian:F2} |\n");

    return text.ToString();
  }
}
