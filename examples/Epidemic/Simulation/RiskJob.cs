// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using Roxy.Entities;
using Roxy.Entities.Collections;

namespace Epidemic.Simulation;

/// <summary>Turns the infectious agents of each cell into the probability of being infected there.</summary>
[StructLayout(LayoutKind.Auto)]
public readonly struct RiskJob(NativeArray<int> infectious, NativeArray<double> risks, double beta, double density)
  : IJobParallelFor {
  public void Execute(int index)
    => risks[index] = EpidemicModel.InfectionProbability(infectious[index], beta, density);
}
