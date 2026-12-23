// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace CrowdSample.Simulation;

/// <summary>Resource with the duration of the step and the half size of the square where the crowd walks.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct WalkStep {
  public float Seconds;
  public float HalfExtent;
}
