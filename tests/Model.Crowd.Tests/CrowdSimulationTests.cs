// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.CompilerServices;
using CrowdSample.Simulation;

namespace CrowdSample.Tests;

public sealed class CrowdSimulationTests {
  private const float SECONDS = 1f / 60;

  [Fact]
  public void Equal_steps_give_equal_crowds() {
    using var first = new CrowdSimulation(1_000);
    using var second = new CrowdSimulation(1_000);
    var start = PosesOf(first);
    for (var step = 0; step < 100; step++) {
      first.Step(SECONDS);
      second.Step(SECONDS);
    }

    Assert.Equal(PosesOf(first), PosesOf(second));
    Assert.NotEqual(start, PosesOf(first));
  }

  [Fact]
  public void Walkers_turn_around_at_the_edge() {
    using var simulation = new CrowdSimulation(100);
    for (var step = 0; step < 2_000; step++) simulation.Step(SECONDS);

    // A walker crosses the edge by less than one step before it turns.
    var limit = simulation.HalfExtent + 3 * SECONDS + 0.001f;
    Assert.All(PosesOf(simulation), pose =>
    {
      Assert.InRange(pose.X, -limit, limit);
      Assert.InRange(pose.Z, -limit, limit);
    });
  }

  [Fact]
  public void Moving_and_copying_the_crowd_allocates_nothing() {
    using var simulation = new CrowdSimulation(10_000);
    var poses = new Pose[10_000];
    Run();

    var before = GC.GetAllocatedBytesForCurrentThread();
    Run();
    Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    return;

    void Run() {
      for (var step = 0; step < 100; step++) {
        simulation.Step(SECONDS);
        simulation.CopyPoses(poses);
      }
    }
  }

  [Fact]
  public void A_pose_has_the_size_that_the_shader_reads()
    => Assert.Equal(4 * sizeof(float), Unsafe.SizeOf<Pose>());

  private static Pose[] PosesOf(CrowdSimulation simulation) {
    var poses = new Pose[simulation.Count];
    Assert.Equal(simulation.Count, simulation.CopyPoses(poses));
    return poses;
  }
}
