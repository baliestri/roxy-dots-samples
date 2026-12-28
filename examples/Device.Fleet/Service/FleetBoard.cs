// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace DeviceFleet.Service;

/// <summary>Holds the last publication. The loop writes it, and any thread reads it.</summary>
public sealed class FleetBoard {
  private volatile FleetPublication? _latest;
  private volatile TaskCompletionSource _next = CreateSource();

  /// <exception cref="InvalidOperationException">Nothing was published yet.</exception>
  public FleetPublication Latest => _latest ?? throw new InvalidOperationException("Nothing was published yet.");

  public void Publish(FleetPublication publication) {
    var waiting = _next;
    _latest = publication;
    _next = CreateSource();
    waiting.SetResult();
  }

  /// <summary>
  ///   Waits for a publication after this call, and returns the latest one. A slow caller skips the ones in between.
  /// </summary>
  public async Task<FleetPublication> WaitForNextAsync(CancellationToken cancellationToken) {
    await _next.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
    return Latest;
  }

  // The subscribers must not continue on the thread of the loop.
  private static TaskCompletionSource CreateSource()
    => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
