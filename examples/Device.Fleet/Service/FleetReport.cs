// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Fleet;

namespace DeviceFleet.Service;

/// <summary>What <c>GET /fleet</c> answers.</summary>
/// <param name="PublishedAt">When the loop counted the devices.</param>
/// <param name="Devices">The known devices.</param>
/// <param name="Online">Those that are not offline.</param>
/// <param name="Temperature">The last temperatures of the online devices, or null when there are none.</param>
/// <param name="Alerts">The devices with each alert.</param>
/// <param name="Readings">The readings since the service started.</param>
/// <param name="TickMilliseconds">How long the previous tick took.</param>
/// <param name="SnapshotAt">When the state in the last snapshot of this run was saved, or null if there is none.</param>
public sealed record FleetReport(
  DateTimeOffset PublishedAt,
  int Devices,
  int Online,
  TemperatureSummary? Temperature,
  AlertCounts Alerts,
  ReadingCounts Readings,
  double TickMilliseconds,
  DateTimeOffset? SnapshotAt);
