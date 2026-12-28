// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Microsoft.Extensions.Options;

namespace DeviceFleet.Service;

/// <summary>Sends simulated readings through the same queue as the requests.</summary>
public sealed class Simulator(IOptions<SimulatorOptions> options, ReadingQueue readings, TimeProvider time)
  : BackgroundService {
  private readonly static TimeSpan _period = TimeSpan.FromMilliseconds(100);

  private readonly SimulatorOptions _options = options.Value;

  protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
    if (!_options.Enabled) {
      return;
    }

    var devices = new SimulatedDevices(_options.Devices, TimeSpan.FromSeconds(_options.ReportSeconds));
    var start = time.GetTimestamp();
    using var timer = new PeriodicTimer(_period, time);
    while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
      foreach (var batch in devices.TakeDue(time.GetElapsedTime(start)))
        if (!readings.TryAdd(batch)) {
          readings.Drop(batch.Length);
        }
  }
}
