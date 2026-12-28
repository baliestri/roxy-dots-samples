// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Epidemic.Simulation;

/// <summary>Keeps one object per agent, and visits them in a loop.</summary>
public sealed class ObjectSimulation : IEpidemicSimulation {
  private readonly Agent[] _agents;
  private readonly int[] _infectious;
  private readonly double[] _risks;
  private readonly EpidemicSettings _settings;

  public ObjectSimulation(EpidemicSettings settings) {
    _settings = settings;
    _infectious = new int[settings.CellCount];
    _risks = new double[settings.CellCount];
    _agents = new Agent[settings.Agents];
    for (var index = 0; index < _agents.Length; index++) {
      var cell = EpidemicModel.StartCell(settings.Seed, (uint)index, settings.Side);
      _agents[index] = new Agent((uint)index, cell, EpidemicModel.StartState(settings, (uint)index, cell));
    }

    Totals = CountTotals(0);
  }

  public DayTotals Totals { get; private set; }

  public void Step() {
    var day = Totals.Day + 1;
    var step = DayStep.For(_settings, day);
    Array.Clear(_infectious);
    foreach (var agent in _agents) {
      agent.Cell = EpidemicModel.Move(in step, agent.Id, agent.Cell);
      if (agent.State == HealthState.Infectious) {
        _infectious[agent.Cell]++;
      }
    }

    for (var cell = 0; cell < _risks.Length; cell++)
      _risks[cell] = EpidemicModel.InfectionProbability(_infectious[cell], _settings.Beta, _settings.Density);

    foreach (var agent in _agents)
      agent.State = EpidemicModel.Progress(in step, agent.Id, agent.State, _risks[agent.Cell]);

    Totals = CountTotals(day);
  }

  public void CopyMap(Span<CellTotals> cells) {
    cells.Clear();
    foreach (var agent in _agents) cells[agent.Cell].Add(agent.State);
  }

  public void Dispose() { }

  private DayTotals CountTotals(int day) {
    var totals = new CellTotals();
    foreach (var agent in _agents) totals.Add(agent.State);
    return new DayTotals(day, totals.Susceptible, totals.Infectious, totals.Recovered);
  }

  private sealed class Agent(uint id, int cell, HealthState state) {
    public uint Id { get; } = id;
    public int Cell { get; set; } = cell;
    public HealthState State { get; set; } = state;
  }
}
