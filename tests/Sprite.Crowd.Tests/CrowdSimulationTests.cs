// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Drawing;
using CrowdSample.Simulation;

namespace CrowdSample.Tests;

public sealed class CrowdSimulationTests {
  // Enough for several chunks, which is what a parallel system spreads.
  private const int COUNT = 10_000;
  private const float SECONDS = 1f / 60;

  [Fact]
  public void Every_mode_moves_the_same_crowd() {
    using var systems = new SystemsSimulation(COUNT, false);
    using var parallel = new SystemsSimulation(COUNT, true);
    using var objects = new ObjectsSimulation(COUNT);
    var start = PositionsOf(systems);
    for (var step = 0; step < 100; step++) {
      systems.Step(SECONDS);
      parallel.Step(SECONDS);
      objects.Step(SECONDS);
    }

    Assert.Equal(COUNT, start.Count);
    Assert.Equal(PositionsOf(objects), PositionsOf(systems));
    Assert.Equal(PositionsOf(objects), PositionsOf(parallel));
    Assert.NotEqual(start, PositionsOf(systems));
  }

  [Fact]
  public void Walkers_turn_around_at_the_edges() {
    using var simulation = new SystemsSimulation(100, false);
    for (var step = 0; step < 3_000; step++) simulation.Step(SECONDS);

    // A walker crosses an edge by at most one step, of one pixel, before it turns.
    const float LIMIT = 1.001f;
    Assert.All(PositionsOf(simulation), position =>
    {
      Assert.InRange(position.X, -LIMIT, Field.WIDTH + LIMIT);
      Assert.InRange(position.Y, -LIMIT, Field.HEIGHT + LIMIT);
    });
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void Systems_move_and_hand_over_the_crowd_without_allocating(bool isParallel) {
    using var simulation = new SystemsSimulation(COUNT, isParallel);
    var canvas = new CountingCanvas();
    Run(100);

    var before = GC.GetAllocatedBytesForCurrentThread();
    Run(100);
    Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    Assert.Equal(2_000_000, canvas.Count);
    return;

    void Run(int steps) {
      for (var step = 0; step < steps; step++) {
        simulation.Step(SECONDS);
        simulation.Draw(canvas);
      }
    }
  }

  private static List<(float X, float Y)> PositionsOf(ICrowdSimulation simulation) {
    var canvas = new ListCanvas();
    simulation.Draw(canvas);
    return canvas.Positions;
  }

  private sealed class ListCanvas : ICrowdCanvas {
    public List<(float X, float Y)> Positions { get; } = [];

    public void Draw(float x, float y)
      => Positions.Add((x, y));
  }

  private sealed class CountingCanvas : ICrowdCanvas {
    public int Count { get; private set; }

    public void Draw(float x, float y)
      => Count++;
  }
}
