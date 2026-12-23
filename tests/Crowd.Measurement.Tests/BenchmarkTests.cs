// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace CrowdSample.Measurement.Tests;

public sealed class BenchmarkTests {
  [Fact]
  public void Without_arguments_the_sample_is_interactive()
    => Assert.Null(BenchmarkOptions.Parse([]));

  [Fact]
  public void The_warm_up_is_a_fifth_of_the_measured_frames() {
    Assert.Equal(new BenchmarkOptions(120, 600), BenchmarkOptions.Parse(["--benchmark"]));
    Assert.Equal(new BenchmarkOptions(1, 3), BenchmarkOptions.Parse(["--benchmark", "--frames=3"]));
  }

  [Theory]
  [InlineData("--frames=0")]
  [InlineData("--frames=-1")]
  [InlineData("--frames=many")]
  [InlineData("--bench")]
  public void Invalid_arguments_are_refused(string argument)
    => Assert.Throws<ArgumentException>(() => BenchmarkOptions.Parse(["--benchmark", argument]));

  [Fact]
  public void The_report_is_a_markdown_table() {
    var report =
      BenchmarkReport.Format("Test machine", "Copy", [new BenchmarkResult("Nodes", 50_000, 1.234, 5, 0.5)]);

    Assert.StartsWith(
      "Test machine\n\n| Entities | Mode | Frame median (ms) | Frame p95 (ms) | Copy median (ms) |\n", report,
      StringComparison.Ordinal);
    Assert.EndsWith("| 50,000 | Nodes | 1.23 | 5.00 | 0.50 |\n", report, StringComparison.Ordinal);
  }
}
