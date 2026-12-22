// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Godot;
using Roxy.Entities;
using Roxy.Entities.Godot;

namespace CrowdSample.Simulation;

/// <summary>The World and the schedule that move the crowd. It knows nothing about how the crowd is drawn.</summary>
public sealed class CrowdSimulation : IDisposable {
  private const float SPACING = 2;

  private readonly Schedule _schedule;

  public CrowdSimulation(int count) {
    Count = count;
    var side = (int)MathF.Ceiling(MathF.Sqrt(count));
    HalfExtent = side * SPACING / 2;

    var runtime = new RuntimeBuilder().AddModule<GodotModule>().AddModule<CrowdModule>().Build();
    World = runtime.CreateWorld();
    _schedule = World.Schedule().Group("Simulation", group => group.Add<WalkSystem>()).Build();

    // The same seed gives both drawing modes the same crowd.
    var random = new Random(42);
    for (var index = 0; index < count; index++) {
      var (row, column) = Math.DivRem(index, side);
      var x = (column + 0.5f) * SPACING - HalfExtent;
      var z = (row + 0.5f) * SPACING - HalfExtent;
      var angle = random.NextSingle() * MathF.Tau;
      var transform = new Transform3D(new Basis(Vector3.Up, angle), new Vector3(x, 0, z));

      var entity = World.Create();
      World.Add(entity, InstanceTransform.FromTransform(transform));
      World.Add(entity, new Velocity { X = MathF.Sin(angle) * 3, Z = MathF.Cos(angle) * 3 });
      World.Add<Walker>(entity);
    }
  }

  public int Count { get; }

  /// <summary>Half the side of the square where the crowd walks.</summary>
  public float HalfExtent { get; }

  public World World { get; }

  public void Dispose() {
    _schedule.Dispose();
    World.Dispose();
  }

  public void Step(float seconds) {
    World.SetResource(new WalkStep { Seconds = seconds, HalfExtent = HalfExtent });
    _schedule.Run();
  }
}
