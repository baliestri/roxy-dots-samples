// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Rendering;

[StructLayout(LayoutKind.Sequential)]
public struct RenderEnvironmentState {
  public float TimeOfDay;
  public float ElapsedTime;
  public float WaterLevel;
  public float FogDensity;
  public float SunDirX;
  public float SunDirY;
  public float SunDirZ;
  public float SunIntensity;
  public float SunColorR;
  public float SunColorG;
  public float SunColorB;
  public float AmbientIntensity;
  public float AmbientColorR;
  public float AmbientColorG;
  public float AmbientColorB;
  public uint WeatherKind;
  public float FogColorR;
  public float FogColorG;
  public float FogColorB;
  public uint SelectedPickingId;
}
