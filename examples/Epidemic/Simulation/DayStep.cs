// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Epidemic.Simulation;

/// <summary>Resource with what every agent needs to know about the day.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct DayStep {
  public uint Seed;
  public uint Day;
  public Mixing Mixing;
  public int Side;
  public double RecoveryProbability;

  public static DayStep For(EpidemicSettings settings, int day)
    => new() {
      Seed = settings.Seed,
      Day = (uint)day,
      Mixing = settings.Mixing,
      Side = settings.Side,
      RecoveryProbability = EpidemicModel.RecoveryProbability(settings.Gamma)
    };
}
