// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;
using DeviceFleet.Fleet;

namespace DeviceFleet.Service;

/// <summary>Batches that wait for the next tick. Any thread can add one, and only the loop takes them.</summary>
public sealed class ReadingQueue(int capacity) {
  private readonly Channel<DeviceReading[]> _batches = Channel.CreateBounded<DeviceReading[]>(
    new BoundedChannelOptions(capacity) { SingleReader = true });

  private long _dropped;

  public int Count => _batches.Reader.Count;

  /// <summary>The readings that <see cref="Drop" /> counted.</summary>
  public long Dropped => Interlocked.Read(ref _dropped);

  /// <summary>Returns false when the queue is full. The batch must not change after it is added.</summary>
  public bool TryAdd(DeviceReading[] batch)
    => _batches.Writer.TryWrite(batch);

  public bool TryTake([NotNullWhen(true)] out DeviceReading[]? batch)
    => _batches.Reader.TryRead(out batch);

  /// <summary>Counts readings that nobody will send again, because the queue was full.</summary>
  public void Drop(int readings)
    => Interlocked.Add(ref _dropped, readings);
}
