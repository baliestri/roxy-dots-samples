// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Epidemic.Simulation;

namespace Epidemic.Tests;

public sealed class EpidemicOptionsTests {
  [Fact]
  public void Without_arguments_the_defaults_apply()
    => Assert.Equal(
      new EpidemicOptions(new EpidemicSettings(1_000_000, 42, 0.4, 0.1, Mixing.Local), 1_000, SimulationMode.Parallel,
        null, 30, false),
      Parse());

  [Fact]
  public void Every_argument_is_read()
    => Assert.Equal(
      new EpidemicOptions(new EpidemicSettings(5_000, 4_294_967_295, 0.25, 1, Mixing.Uniform), 90,
        SimulationMode.Objects, "some=where", 7, false),
      Parse("--agents=5000", "--seed=4294967295", "--beta=0.25", "--gamma=1", "--mixing=uniform", "--days=90",
        "--mode=objects", "--output=some=where", "--images=7"));

  [Fact]
  public void The_benchmark_has_its_own_number_of_days() {
    Assert.True(Parse("--benchmark").IsBenchmark);
    Assert.Equal(120, Parse("--benchmark").Days);
    Assert.Equal(5, Parse("--days=5", "--benchmark", "--seed=1").Days);
  }

  [Theory]
  [InlineData("agents=5000")]
  [InlineData("--unknown=1")]
  [InlineData("--Agents=5000")]
  [InlineData("--agents")]
  [InlineData("--agents=")]
  [InlineData("--agents=999")]
  [InlineData("--agents=10000001")]
  [InlineData("--agents=5,000")]
  [InlineData("--days=0")]
  [InlineData("--days=10001")]
  [InlineData("--seed=-1")]
  [InlineData("--beta=-0.1")]
  [InlineData("--beta=10.1")]
  [InlineData("--gamma=NaN")]
  [InlineData("--gamma=0,1")]
  [InlineData("--mixing=Local")]
  [InlineData("--mixing=0")]
  [InlineData("--mode=threads")]
  [InlineData("--output=")]
  [InlineData("--images=0", "--output=here")]
  [InlineData("--images=30")]
  [InlineData("--days=5", "--days=5")]
  [InlineData("--benchmark=true")]
  [InlineData("--benchmark", "--agents=5000")]
  [InlineData("--benchmark", "--output=here")]
  public void Anything_else_is_rejected_in_one_line(params string[] arguments) {
    Assert.False(EpidemicOptions.TryParse(arguments, out var options, out var error));
    Assert.Null(options);
    Assert.NotEmpty(error);
    Assert.DoesNotContain('\n', error);
  }

  private static EpidemicOptions Parse(params string[] arguments) {
    Assert.True(EpidemicOptions.TryParse(arguments, out var options, out var error), error);
    return options;
  }
}
