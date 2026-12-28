// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Benchmark;

namespace DeviceFleet.Tests;

public sealed class BenchmarkArgumentsTests {
  [Theory]
  [InlineData("--benchmark", 20)]
  [InlineData("--benchmark --rounds=1", 1)]
  [InlineData("--rounds=10000 --benchmark", 10_000)]
  public void It_reads_the_rounds(string arguments, int rounds) {
    Assert.True(BenchmarkArguments.IsBenchmark(arguments.Split(' ')));
    Assert.Equal(rounds, BenchmarkArguments.ParseRounds(arguments.Split(' ')));
  }

  [Theory]
  [InlineData("--rounds=0")]
  [InlineData("--rounds=10001")]
  [InlineData("--rounds=many")]
  [InlineData("--Fleet:Workers=2")]
  public void It_names_an_argument_that_it_does_not_take(string argument) {
    var exception = Assert.Throws<FormatException>(() => BenchmarkArguments.ParseRounds(["--benchmark", argument]));
    Assert.Contains($"'{argument}'", exception.Message, StringComparison.Ordinal);
  }

  [Fact]
  public void The_service_does_not_run_it_by_itself()
    => Assert.False(BenchmarkArguments.IsBenchmark(["--Fleet:Workers=2"]));
}
