// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace DeviceFleet.Tests;

/// <summary>A clock that moves only when a test says so.</summary>
public sealed class ManualTime : TimeProvider {
  private DateTimeOffset _now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

  public override long TimestampFrequency => TimeSpan.TicksPerSecond;

  public override DateTimeOffset GetUtcNow()
    => _now;

  public override long GetTimestamp()
    => _now.UtcTicks;

  public void Advance(TimeSpan time)
    => _now += time;
}
