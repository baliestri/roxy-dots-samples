// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using DeviceFleet.Fleet;
using Microsoft.Extensions.Options;

namespace DeviceFleet.Service;

/// <summary>
///   Owns the fleet, and does the work of each tick. Only the loop may call it, because a World accepts one thread at a
///   time.
/// </summary>
public sealed partial class FleetEngine : IDisposable {
  private readonly FleetBoard _board;
  private readonly ArrayBufferWriter<byte> _buffer = new();
  private readonly WorldFleet _fleet;
  private readonly ILogger<FleetEngine> _logger;
  private readonly DeviceQuestions _questions;
  private readonly ReadingQueue _readings;
  private readonly RecentAlerts _recent;
  private readonly Interval _second;
  private readonly SnapshotFile _snapshot;
  private readonly Interval _snapshotInterval;
  private readonly TimeProvider _time;
  private TimeSpan _lastTick;
  private DateTimeOffset? _snapshotAt;
  private Task<DateTimeOffset?> _write = Task.FromResult<DateTimeOffset?>(null);

  /// <exception cref="InvalidDataException">There is a snapshot, and it cannot be restored.</exception>
  public FleetEngine(IOptions<FleetOptions> options, ReadingQueue readings, DeviceQuestions questions, FleetBoard board,
    SnapshotFile snapshot, TimeProvider time, ILogger<FleetEngine> logger) {
    _readings = readings;
    _questions = questions;
    _board = board;
    _snapshot = snapshot;
    _time = time;
    _logger = logger;
    _second = new Interval(TimeSpan.FromSeconds(1), time);
    _snapshotInterval = new Interval(TimeSpan.FromSeconds(options.Value.SnapshotSeconds), time);
    _fleet = Open(options.Value);
    _recent = new RecentAlerts(_fleet.ListActiveAlerts());
    Publish();
  }

  private long Now => _time.GetUtcNow().ToUnixTimeMilliseconds();

  public void Dispose()
    => _fleet.Dispose();

  /// <summary>Applies what is waiting, updates the alerts, and answers.</summary>
  public void Tick() {
    var start = _time.GetTimestamp();
    var isSecond = _second.HasPassed();
    ApplyReadings();
    _fleet.Evaluate(Now);
    if (isSecond) {
      _fleet.DetectOffline(Now);
    }

    _recent.Add(_fleet.TakeAlertChanges());
    _questions.Answer(_fleet);
    if (isSecond) {
      Publish();
    }

    // One write at a time, because they share the buffer and the file.
    if (_snapshot.IsEnabled &&
        _write.IsCompleted &&
        _snapshotInterval.HasPassed()) {
      _write = WriteAsync(Save());
    }

    _lastTick = _time.GetElapsedTime(start);
  }

  /// <summary>Applies everything that was accepted, and writes the last snapshot.</summary>
  public async Task FinishAsync() {
    await _write.ConfigureAwait(false);
    ApplyReadings();
    if (_snapshot.IsEnabled) {
      Save();
      _snapshot.Write(_buffer.WrittenSpan);
    }
  }

  private WorldFleet Open(FleetOptions options) {
    if (!_snapshot.IsEnabled ||
        _snapshot.Read() is not { } snapshot) {
      return new WorldFleet(options.ToLimits(), Now, options.Workers);
    }

    try {
      return WorldFleet.Restore(snapshot, options.ToLimits(), Now, options.Workers);
    }
    catch (Exception exception) when (exception is InvalidDataException or InvalidOperationException) {
      throw new InvalidDataException(
        $"The snapshot '{_snapshot.Path}' cannot be restored: {exception.Message} Move it away to start with an empty fleet.",
        exception);
    }
  }

  // Only what was waiting at the start, so that a constant flow cannot keep a tick from ending.
  private void ApplyReadings() {
    for (var waiting = _readings.Count; waiting > 0 && _readings.TryTake(out var batch); waiting--)
      _fleet.Apply(batch, Now);
  }

  private void Publish() {
    if (_write is { IsCompletedSuccessfully: true, Result: { } savedAt }) {
      _snapshotAt = savedAt;
    }

    var summary = _fleet.Summarize();
    var report = new FleetReport(
      _time.GetUtcNow(),
      summary.Devices,
      summary.Online,
      summary.Temperature,
      summary.Alerts,
      summary.Readings with { Ignored = summary.Readings.Ignored + _readings.Dropped },
      Math.Round(_lastTick.TotalMilliseconds, 3),
      _snapshotAt);
    _board.Publish(new FleetPublication(report, new AlertReport(summary.Alerts, _recent.ToEntries())));
  }

  private DateTimeOffset Save() {
    _buffer.ResetWrittenCount();
    _fleet.Save(_buffer);
    return _time.GetUtcNow();
  }

  /// <summary>Returns when the state was saved, or null when it could not be written.</summary>
  private async Task<DateTimeOffset?> WriteAsync(DateTimeOffset savedAt) {
    try {
      // Away from the loop, which goes on with the next ticks.
      await Task.Run(() => _snapshot.Write(_buffer.WrittenSpan)).ConfigureAwait(false);
      return savedAt;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) {
      LogSnapshotFailure(_snapshot.Path, exception);
      return null;
    }
  }

  [LoggerMessage(Level = LogLevel.Error,
    Message = "The snapshot '{Path}' was not written. The previous one is still there. Trying again later.")]
  private partial void LogSnapshotFailure(string path, Exception exception);
}
