// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Entities;
using Roxy.Entities.Collections;

namespace Epidemic.Simulation;

/// <summary>Keeps the agents in a World, and advances them with systems and a job.</summary>
public sealed class WorldSimulation : IEpidemicSimulation {
  private const int CELLS_PER_BATCH = 1024;
  private const string SPREAD = "Spread";
  private const string PROGRESS = "Progress";

  private readonly PreparedQuery _agents;
  private readonly Schedule _schedule;
  private readonly EpidemicSettings _settings;
  private readonly TotalsWork _totals = new();
  private readonly WorkerPool? _workers;
  private readonly World _world;
  private NativeArray<int> _infectious;
  private NativeArray<double> _risks;

  /// <param name="settings">The epidemic to simulate.</param>
  /// <param name="workers">The threads that help the calling one. Without them, everything runs on it.</param>
  public WorldSimulation(EpidemicSettings settings, int workers) {
    _settings = settings;
    var runtime = new RuntimeBuilder().AddModule<EpidemicModule>();
    if (workers > 0) {
      _workers = new WorkerPool(workers);
      runtime.UseWorkers(_workers);
    }

    _world = runtime.Build().CreateWorld();
    _infectious = new NativeArray<int>(settings.CellCount);
    _risks = new NativeArray<double>(settings.CellCount);
    _schedule = _world.Schedule()
      .Group(SPREAD, group =>
      {
        group.Add<MoveSystem>();
        if (_workers is null) {
          group.Add(new CountSystem(_infectious));
        }
        else {
          group.Add(new ParallelCountSystem(_infectious));
        }
      })
      .Group(PROGRESS, group => group.Add(new ProgressSystem(_risks)))
      .Build();
    _agents = _world.Query().Read<Cell>().Read<Health>().Prepare();

    for (var agent = 0u; agent < settings.Agents; agent++) {
      var cell = EpidemicModel.StartCell(settings.Seed, agent, settings.Side);
      var entity = _world.Create();
      _world.Add(entity, new AgentId { Value = agent });
      _world.Add(entity, new Cell { Index = cell });
      _world.Add(entity, new Health { State = EpidemicModel.StartState(settings, agent, cell) });
    }

    Totals = CountTotals(0);
  }

  public DayTotals Totals { get; private set; }

  public void Step() {
    var day = Totals.Day + 1;
    _world.SetResource(DayStep.For(_settings, day));
    _infectious.Clear();
    _schedule.Run(SPREAD);

    new RiskJob(_infectious, _risks, _settings.Beta, _settings.Density)
      .Schedule(_workers, _settings.CellCount, CELLS_PER_BATCH)
      .Complete();
    _schedule.Run(PROGRESS);

    Totals = CountTotals(day);
  }

  public void CopyMap(Span<CellTotals> cells) {
    cells.Clear();
    using var scope = _agents.Read();
    foreach (var chunk in scope) {
      var positions = chunk.Read<Cell>();
      var states = chunk.Read<Health>();
      for (var row = 0; row < positions.Length; row++) cells[positions[row].Index].Add(states[row].State);
    }
  }

  public void Dispose() {
    _schedule.Dispose();
    _world.Dispose();
    _workers?.Dispose();
    _infectious.Dispose();
    _risks.Dispose();
  }

  private DayTotals CountTotals(int day) {
    using (var scope = _agents.Read()) {
      scope.ForEachParallel(_totals);
    }

    return _totals.Take(day);
  }
}
