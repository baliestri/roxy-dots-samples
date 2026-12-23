// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Simulation;
using Roxy.Entities.Stride;

namespace CrowdSample.Tests;

public sealed class CrowdSimulationTests {
  [Fact]
  public void Equal_steps_give_equal_crowds() {
    using var first = new CrowdSimulation(1_000);
    using var second = new CrowdSimulation(1_000);
    var start = Transforms(first);
    for (var step = 0; step < 100; step++) {
      first.Step(1f / 60);
      second.Step(1f / 60);
    }

    Assert.Equal(1_000, start.Count);
    Assert.Equal(Transforms(first), Transforms(second));
    Assert.NotEqual(start, Transforms(first));
  }

  [Fact]
  public void Walkers_turn_around_at_the_edge() {
    using var simulation = new CrowdSimulation(100);
    const float SECONDS = 1f / 60;
    for (var step = 0; step < 2_000; step++) simulation.Step(SECONDS);

    // A walker crosses the edge by less than one step before it turns.
    var limit = simulation.HalfExtent + 3 * SECONDS + 0.001f;
    Assert.All(Transforms(simulation), transform =>
    {
      Assert.InRange(transform.OriginX, -limit, limit);
      Assert.InRange(transform.OriginZ, -limit, limit);
    });
  }

  private static List<InstanceTransform> Transforms(CrowdSimulation simulation) {
    var query = simulation.World.Query().All<Walker>().Read<InstanceTransform>().Prepare();
    var column = query.Column<InstanceTransform>();
    var transforms = new List<InstanceTransform>();
    using var scope = query.Read();
    foreach (var chunk in scope) transforms.AddRange(chunk.Read(column));
    return transforms;
  }
}
