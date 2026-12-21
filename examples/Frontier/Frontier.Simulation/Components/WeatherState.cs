// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Simulation.Components;

[StructLayout(LayoutKind.Sequential)]
public struct WeatherState {
  public float TemperatureC;
  public WeatherCondition Condition;
  public float CloudDensity;
  public float WindX;
  public float WindZ;
}
