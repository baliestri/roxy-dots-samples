// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Entities;

namespace DeviceFleet.Fleet;

/// <summary>Is enabled while a device reports. Disabling it does not move the device to another chunk.</summary>
[Component]
public struct Online : IEnableableComponent;
