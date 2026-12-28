// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Entities;

namespace DeviceFleet.Fleet;

/// <summary>Registers the components of this sample, and the resource that snapshots include.</summary>
[Module]
[RegistersResource<FleetClock>(nameof(FleetClock))]
public partial struct FleetModule;
