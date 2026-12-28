// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Epidemic.Simulation;

/// <summary>How many agents of a cell are in each state.</summary>
[StructLayout(LayoutKind.Sequential)]
public record struct CellTotals(int Susceptible, int Infectious, int Recovered) {
  public void Add(HealthState state) {
    switch (state) {
      case HealthState.Susceptible: Susceptible++; break;
      case HealthState.Infectious: Infectious++; break;
      default: Recovered++; break;
    }
  }
}
