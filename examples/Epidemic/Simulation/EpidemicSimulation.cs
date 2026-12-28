// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Epidemic.Simulation;

/// <summary>Creates the simulation of a mode.</summary>
public static class EpidemicSimulation {
  public static IEpidemicSimulation Create(SimulationMode mode, EpidemicSettings settings)
    => mode switch {
      SimulationMode.Systems => new WorldSimulation(settings, 0),
      // About one thread per physical core, with the calling thread.
      SimulationMode.Parallel => new WorldSimulation(settings, Math.Max(1, Environment.ProcessorCount / 2 - 1)),
      SimulationMode.Objects => new ObjectSimulation(settings),
      var _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null)
    };
}
