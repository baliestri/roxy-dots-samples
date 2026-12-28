// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace DeviceFleet.Service;

/// <summary>Says when a period has passed. It does not follow changes to the clock of the system.</summary>
public sealed class Interval(TimeSpan period, TimeProvider time) {
  private long _last = time.GetTimestamp();

  /// <summary>Returns true once per period, and starts the next one.</summary>
  public bool HasPassed() {
    if (time.GetElapsedTime(_last) < period) {
      return false;
    }

    _last = time.GetTimestamp();
    return true;
  }
}
