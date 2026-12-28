// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Microsoft.Extensions.Options;

namespace DeviceFleet.Service;

/// <summary>Calls the engine on a fixed tick, and finishes its work when the service stops.</summary>
public sealed class FleetLoop(
  FleetEngine engine,
  DeviceQuestions questions,
  IOptions<FleetOptions> options,
  TimeProvider time) : BackgroundService {
  /// <summary>Whether everything that was accepted is applied and saved. An error in the loop stops the service before that.</summary>
  public bool HasFinished { get; private set; }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
    try {
      // It may continue on another thread after each wait, but never runs twice at the same time.
      using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(options.Value.TickMilliseconds), time);
      while (await WaitAsync(timer, stoppingToken).ConfigureAwait(false)) engine.Tick();

      await engine.FinishAsync().ConfigureAwait(false);
      HasFinished = true;
    }
    finally {
      questions.Close();
    }
  }

  private static async Task<bool> WaitAsync(PeriodicTimer timer, CancellationToken stoppingToken) {
    try {
      return await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false);
    }
    catch (OperationCanceledException) {
      return false;
    }
  }
}
