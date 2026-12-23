// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace CrowdSample.Measurement;

/// <summary>Keeps the most recent durations, in milliseconds, and summarizes them.</summary>
public sealed class FrameSamples {
  private readonly double[] _sorted;
  private readonly double[] _values;
  private int _next;

  public FrameSamples(int capacity) {
    ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
    _values = new double[capacity];
    _sorted = new double[capacity];
  }

  public int Count { get; private set; }

  public void Add(double milliseconds) {
    _values[_next] = milliseconds;
    _next = (_next + 1) % _values.Length;
    Count = Math.Min(Count + 1, _values.Length);
  }

  public void Clear() {
    _next = 0;
    Count = 0;
  }

  /// <summary>
  ///   Returns the smallest sample that is not below <paramref name="fraction" /> of them (nearest rank), or zero
  ///   without samples. 0.5 is the median.
  /// </summary>
  public double Percentile(double fraction) {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fraction);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(fraction, 1);
    if (Count == 0) {
      return 0;
    }

    var sorted = _sorted.AsSpan(0, Count);
    _values.AsSpan(0, Count).CopyTo(sorted);
    sorted.Sort();
    return sorted[(int)Math.Ceiling(fraction * Count) - 1];
  }
}
