// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using Roxy.Entities;

namespace DeviceFleet.Fleet;

/// <summary>The last reading of a device, and when it arrived.</summary>
[Component]
[StructLayout(LayoutKind.Sequential)]
public struct Reading : IComponent {
  public long ReceivedAt;
  public float Temperature;
  public float Battery;
}
