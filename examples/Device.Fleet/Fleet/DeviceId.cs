// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Entities;

namespace DeviceFleet.Fleet;

/// <summary>The number that a device reports with. It never changes.</summary>
[Component]
public struct DeviceId : IComponent {
  public uint Number;
}
