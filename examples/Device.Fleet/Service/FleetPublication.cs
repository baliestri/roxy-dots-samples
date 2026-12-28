// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace DeviceFleet.Service;

/// <summary>What the loop publishes for every request to read. It never changes.</summary>
public sealed record FleetPublication(FleetReport Fleet, AlertReport Alerts);
