// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using Roxy.Entities;

namespace CrowdSample.Simulation;

/// <summary>Movement in pixels per second.</summary>
[Component]
[StructLayout(LayoutKind.Sequential)]
public struct Velocity : IComponent {
  public float X;
  public float Y;
}
