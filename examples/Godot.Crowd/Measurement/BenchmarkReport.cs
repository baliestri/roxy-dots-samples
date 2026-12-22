// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Globalization;
using System.Text;

namespace CrowdSample.Measurement;

/// <summary>Formats the results as Markdown, ready for the README.</summary>
public static class BenchmarkReport {
  public static string Format(string environment, IEnumerable<BenchmarkResult> results) {
    var text = new StringBuilder();
    text.Append(environment).Append("\n\n");
    text.Append("| Entities | Mode | Frame median (ms) | Frame p95 (ms) | Copy median (ms) |\n");
    text.Append("| ---: | --- | ---: | ---: | ---: |\n");
    foreach (var result in results)
      text.Append(CultureInfo.InvariantCulture,
        $"| {result.Count:N0} | {result.Mode} | {result.FrameMedian:F2} | {result.Frame95:F2} | {result.CopyMedian:F2} |\n");

    return text.ToString();
  }
}
