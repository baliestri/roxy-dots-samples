// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Fleet;

namespace DeviceFleet.Service;

/// <summary>What <c>GET /devices/{id}</c> answers.</summary>
/// <param name="Device">The number of the device.</param>
/// <param name="Temperature">The last temperature, in degrees Celsius.</param>
/// <param name="Battery">The last battery level, in percent.</param>
/// <param name="ReceivedAt">When the last reading arrived.</param>
/// <param name="Alerts">The names of the active alerts.</param>
/// <param name="AlertsAt">When the alerts last changed, or null if they never did.</param>
public sealed record DeviceReport(
  uint Device,
  float Temperature,
  float Battery,
  DateTimeOffset ReceivedAt,
  IReadOnlyList<string> Alerts,
  DateTimeOffset? AlertsAt) {
  public static DeviceReport From(DeviceState state)
    => new(
      state.Reading.Device,
      state.Reading.Temperature,
      state.Reading.Battery,
      DateTimeOffset.FromUnixTimeMilliseconds(state.ReceivedAt),
      AlertEntry.NamesOf(state.Alerts),
      state.AlertsAt == 0 ? null : DateTimeOffset.FromUnixTimeMilliseconds(state.AlertsAt));
}
