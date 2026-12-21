// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Simulation.Components;

[StructLayout(LayoutKind.Sequential)]
public struct SimulationClock {
  public ulong Tick;
  public float ElapsedSeconds;
  public float TimeOfDay;
  public int DayCount;
  public float StepDt;
  public int SpeedMultiplier;
  public byte IsPaused;
}
