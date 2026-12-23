// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using Roxy.Entities;

namespace CrowdSample.Simulation;

/// <summary>Where a walker is, in pixels from the top left corner.</summary>
[Component]
[StructLayout(LayoutKind.Sequential)]
public struct Position : IComponent {
  public float X;
  public float Y;
}
