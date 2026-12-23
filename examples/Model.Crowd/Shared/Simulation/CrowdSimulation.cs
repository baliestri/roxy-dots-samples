// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Entities;

namespace CrowdSample.Simulation;

/// <summary>The World and the schedule that move the crowd. It knows nothing about how the crowd is drawn.</summary>
public sealed class CrowdSimulation : IDisposable {
  private const float SPACING = 2;
  private readonly QueryColumn<Pose> _poses;
  private readonly PreparedQuery _query;
  private readonly Schedule _schedule;
  private readonly World _world;

  public CrowdSimulation(int count) {
    Count = count;
    var side = (int)MathF.Ceiling(MathF.Sqrt(count));
    HalfExtent = side * SPACING / 2;
    _world = new RuntimeBuilder().AddModule<CrowdModule>().Build().CreateWorld();
    _schedule = _world.Schedule().Group("Simulation", group => group.Add<WalkSystem>()).Build();
    _query = _world.Query().All<Walker>().Read<Pose>().Prepare();
    _poses = _query.Column<Pose>();

    // The same seed gives both drawing modes the same crowd.
    var random = new Random(42);
    for (var index = 0; index < count; index++) {
      var (row, column) = Math.DivRem(index, side);
      var (sin, cos) = MathF.SinCos(random.NextSingle() * MathF.Tau);
      var entity = _world.Create();
      _world.Add(entity, new Pose {
        X = (column + 0.5f) * SPACING - HalfExtent,
        Z = (row + 0.5f) * SPACING - HalfExtent,
        Sin = sin,
        Cos = cos
      });
      _world.Add(entity, new Velocity { X = sin * 3, Z = cos * 3 });
      _world.Add<Walker>(entity);
    }
  }

  public int Count { get; }

  /// <summary>Half the side of the square where the crowd walks.</summary>
  public float HalfExtent { get; }

  public void Dispose() {
    _schedule.Dispose();
    _world.Dispose();
  }

  public void Step(float seconds) {
    _world.SetResource(new WalkStep { Seconds = seconds, HalfExtent = HalfExtent });
    _schedule.Run();
  }

  /// <summary>Copies the poses, a whole chunk at a time, and returns how many there are.</summary>
  public int CopyPoses(Span<Pose> destination) {
    using var scope = _query.Read();
    var count = 0;
    foreach (var chunk in scope) {
      var poses = chunk.Read(_poses);
      poses.CopyTo(destination[count..]);
      count += poses.Length;
    }

    return count;
  }
}
