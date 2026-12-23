// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Drawing;
using Roxy.Entities;

namespace CrowdSample.Simulation;

/// <summary>Keeps the crowd in a World and moves it with a schedule.</summary>
public sealed class SystemsSimulation : ICrowdSimulation {
  private readonly QueryColumn<Position> _positions;
  private readonly PreparedQuery _query;
  private readonly Schedule _schedule;
  private readonly WorkerPool? _workers;
  private readonly World _world;

  public SystemsSimulation(int count, bool isParallel) {
    var runtime = new RuntimeBuilder().AddModule<CrowdModule>();
    if (isParallel) {
      // About one thread per physical core, with the calling thread.
      _workers = new WorkerPool(Math.Max(1, Environment.ProcessorCount / 2 - 1));
      runtime.UseWorkers(_workers);
    }

    _world = runtime.Build().CreateWorld();
    _schedule = _world.Schedule().Group("Simulation", group =>
    {
      if (isParallel) {
        group.Add<ParallelWalkSystem>();
      }
      else {
        group.Add<WalkSystem>();
      }
    }).Build();
    _query = _world.Query().All<Walker>().Read<Position>().Prepare();
    _positions = _query.Column<Position>();
    foreach (var (position, velocity) in Field.Spawn(count)) {
      var entity = _world.Create();
      _world.Add(entity, position);
      _world.Add(entity, velocity);
      _world.Add<Walker>(entity);
    }
  }

  public void Step(float seconds) {
    _world.SetResource(new WalkStep { Seconds = seconds });
    _schedule.Run();
  }

  public void Draw(ICrowdCanvas canvas) {
    using var scope = _query.Read();
    foreach (var chunk in scope)
      foreach (ref readonly var position in chunk.Read(_positions))
        canvas.Draw(position.X, position.Y);
  }

  public void Dispose() {
    _schedule.Dispose();
    _world.Dispose();
    _workers?.Dispose();
  }
}
