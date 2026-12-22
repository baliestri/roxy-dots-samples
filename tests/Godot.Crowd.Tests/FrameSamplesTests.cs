// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Measurement;

namespace CrowdSample.Tests;

public sealed class FrameSamplesTests {
  [Fact]
  public void Without_samples_every_percentile_is_zero()
    => Assert.Equal(0, new FrameSamples(4).Percentile(0.5));

  [Fact]
  public void Percentiles_use_the_nearest_rank_of_unordered_samples() {
    var samples = new FrameSamples(100);
    for (var value = 100; value >= 1; value--) samples.Add(value);

    Assert.Equal(50, samples.Percentile(0.5));
    Assert.Equal(95, samples.Percentile(0.95));
    Assert.Equal(100, samples.Percentile(1));
  }

  [Fact]
  public void New_samples_replace_the_oldest() {
    var samples = new FrameSamples(3);
    foreach (var value in new double[] { 100, 1, 2, 3 }) samples.Add(value);

    Assert.Equal(3, samples.Count);
    Assert.Equal(3, samples.Percentile(1));
  }

  [Fact]
  public void Clear_forgets_every_sample() {
    var samples = new FrameSamples(3);
    samples.Add(9);
    samples.Clear();
    samples.Add(1);

    Assert.Equal(1, samples.Count);
    Assert.Equal(1, samples.Percentile(1));
  }
}
