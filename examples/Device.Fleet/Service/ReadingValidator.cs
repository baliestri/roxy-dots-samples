// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Globalization;
using DeviceFleet.Fleet;

namespace DeviceFleet.Service;

/// <summary>Checks the batches that arrive from outside.</summary>
public static class ReadingValidator {
  public const int MAXIMUM_READINGS = 10_000;

  /// <summary>Returns the first problem, or null when the batch is valid.</summary>
  public static (string Field, string Message)? FindProblem(ReadOnlySpan<DeviceReading> batch) {
    if (batch.Length is 0 or > MAXIMUM_READINGS) {
      return ("readings", string.Create(CultureInfo.InvariantCulture,
        $"A batch must have from 1 to {MAXIMUM_READINGS} readings."));
    }

    for (var index = 0; index < batch.Length; index++) {
      var (field, message) = batch[index] switch {
        { Device: 0 } => ("device", "The number of a device starts at 1."),
        { Temperature: not (>= -100 and <= 200) } => ("temperature", "The temperature must be from -100 to 200."),
        { Battery: not (>= 0 and <= 100) } => ("battery", "The battery must be from 0 to 100."),
        var _ => (null, "")
      };
      if (field is not null) {
        return (string.Create(CultureInfo.InvariantCulture, $"[{index}].{field}"), message);
      }
    }

    return null;
  }
}
