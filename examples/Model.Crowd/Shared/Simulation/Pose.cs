// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using Roxy.Entities;

namespace CrowdSample.Simulation;

/// <summary>
///   Where a walker stands on the ground, and the sine and cosine of the angle it faces. The shader reads these 16 bytes
///   as they are.
/// </summary>
[Component]
[StructLayout(LayoutKind.Sequential)]
public struct Pose : IComponent {
  public float X;
  public float Z;
  public float Sin;
  public float Cos;
}
