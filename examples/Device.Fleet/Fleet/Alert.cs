// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using Roxy.Entities;

namespace DeviceFleet.Fleet;

/// <summary>
///   The active alerts of a device. Systems read it and write only a change, so that a <c>Changed</c> filter skips the
///   chunks where nothing happened.
/// </summary>
[Component]
[StructLayout(LayoutKind.Sequential)]
public struct Alert : IComponent {
  public long ChangedAt;

  /// <summary>The tick of the last change. It tells apart the devices of a chunk that the filter lets through.</summary>
  public long ChangedTick;

  public Alerts Active;
}
