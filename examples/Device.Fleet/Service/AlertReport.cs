// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Fleet;

namespace DeviceFleet.Service;

/// <summary>What <c>GET /alerts</c> answers.</summary>
/// <param name="Active">The devices with each alert.</param>
/// <param name="Recent">The last changes, with the newest first.</param>
public sealed record AlertReport(AlertCounts Active, IReadOnlyList<AlertEntry> Recent);
