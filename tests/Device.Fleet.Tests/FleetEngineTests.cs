// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Fleet;
using DeviceFleet.Service;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DeviceFleet.Tests;

public sealed class FleetEngineTests : IDisposable {
  private readonly FleetBoard _board = new();
  private readonly TemporaryDirectory _directory = new();
  private readonly DeviceQuestions _questions = new(2);
  private readonly ReadingQueue _readings = new(4);
  private readonly ManualTime _time = new();

  public void Dispose()
    => _directory.Dispose();

  [Fact]
  public void It_publishes_when_it_opens_and_then_once_per_second() {
    using var engine = Open();
    var first = _board.Latest;
    Assert.Equal(0, first.Fleet.Devices);

    _readings.TryAdd([new DeviceReading(1, 90, 50)]);
    _readings.Drop(7);
    TickAfter(engine, 999);
    Assert.Same(first, _board.Latest);

    TickAfter(engine, 1);
    var (fleet, alerts) = _board.Latest;
    Assert.Equal((1, 1), (fleet.Devices, fleet.Online));
    Assert.Equal(new ReadingCounts(1, 7), fleet.Readings);
    Assert.Equal(new AlertCounts(1, 0, 0), alerts.Active);
    var entry = Assert.Single(alerts.Recent);
    Assert.Equal((1u, "highTemperature"), (entry.Device, Assert.Single(entry.Alerts)));
  }

  [Fact]
  public async Task It_answers_a_question_at_the_next_tick() {
    using var engine = Open();
    _readings.TryAdd([new DeviceReading(1, 20, 50)]);
    Assert.True(_questions.TryAsk(1, out var known));
    Assert.True(_questions.TryAsk(2, out var unknown));
    Assert.False(_questions.TryAsk(3, out var _));
    Assert.False(known.IsCompleted);

    TickAfter(engine, 100);
    Assert.Equal(new DeviceReading(1, 20, 50), (await known)?.Reading);
    Assert.Null(await unknown);

    Assert.True(_questions.TryAsk(1, out var late));
    _questions.Close();
    await Assert.ThrowsAsync<TaskCanceledException>(() => late);
    Assert.False(_questions.TryAsk(1, out var _));
  }

  [Fact]
  public void A_device_goes_offline_when_it_is_silent() {
    using var engine = Open();
    _readings.TryAdd([new DeviceReading(1, 20, 50)]);
    TickAfter(engine, 1_000);
    TickAfter(engine, 29_000);
    Assert.Equal(1, _board.Latest.Fleet.Online);
    TickAfter(engine, 1_000);
    Assert.Equal(0, _board.Latest.Fleet.Online);
    Assert.Null(_board.Latest.Fleet.Temperature);
  }

  [Fact]
  public void The_newest_alerts_come_first_and_the_oldest_are_forgotten() {
    using var engine = Open();
    _readings.TryAdd([.. Enumerable.Range(1, 90).Select(device => new DeviceReading((uint)device, 90, 50))]);
    TickAfter(engine, 1_000);
    _readings.TryAdd([.. Enumerable.Range(91, 20).Select(device => new DeviceReading((uint)device, 90, 50))]);
    TickAfter(engine, 1_000);

    var recent = _board.Latest.Alerts.Recent;
    Assert.Equal(RecentAlerts.CAPACITY, recent.Count);
    Assert.Equal((110u, 11u), (recent[0].Device, recent[^1].Device));
    Assert.True(recent[0].At > recent[^1].At);
  }

  [Fact]
  public async Task It_opens_with_what_it_saved_when_it_finished() {
    using (var engine = Open()) {
      _readings.TryAdd([new DeviceReading(1, 90, 50), new DeviceReading(2, 20, 50)]);
      TickAfter(engine, 1_000);

      // Accepted after the last tick, and still saved.
      _readings.TryAdd([new DeviceReading(3, 20, 50)]);
      await engine.FinishAsync();
    }

    using var next = Open();
    var (fleet, alerts) = _board.Latest;
    Assert.Equal((3, new ReadingCounts(0, 0)), (fleet.Devices, fleet.Readings));
    Assert.Null(fleet.SnapshotAt);
    Assert.Equal(1u, Assert.Single(alerts.Recent).Device);
  }

  [Fact]
  public async Task It_saves_at_each_interval() {
    using var engine = Open();
    _readings.TryAdd([new DeviceReading(1, 20, 50)]);
    TickAfter(engine, 59_999);
    Assert.False(File.Exists(_directory.SnapshotPath));
    TickAfter(engine, 1);
    var savedAt = _time.GetUtcNow();
    await WaitForSnapshotAsync(engine);
    Assert.Equal(savedAt, _board.Latest.Fleet.SnapshotAt);
    using var restored = WorldFleet.Restore(await File.ReadAllBytesAsync(_directory.SnapshotPath,
      TestContext.Current.CancellationToken), new FleetLimits(10, 1_000), 0, 0);
    Assert.True(restored.TryGet(1, out var _));
  }

  [Fact]
  public async Task A_failed_snapshot_keeps_the_previous_one_and_the_engine_running() {
    using var engine = Open();
    _readings.TryAdd([new DeviceReading(1, 20, 50)]);
    TickAfter(engine, 60_000);
    await WaitForSnapshotAsync(engine);
    var savedAt = _board.Latest.Fleet.SnapshotAt;
    var previous = await File.ReadAllBytesAsync(_directory.SnapshotPath, TestContext.Current.CancellationToken);

    // A directory with the name of the temporary file.
    var blocker = Directory.CreateDirectory($"{_directory.SnapshotPath}.tmp");
    _readings.TryAdd([new DeviceReading(2, 20, 50)]);
    TickAfter(engine, 60_000);
    await Assert.ThrowsAnyAsync<Exception>(engine.FinishAsync);
    TickAfter(engine, 1_000);
    Assert.Equal((2, savedAt), (_board.Latest.Fleet.Devices, _board.Latest.Fleet.SnapshotAt));
    Assert.Equal(previous,
      await File.ReadAllBytesAsync(_directory.SnapshotPath, TestContext.Current.CancellationToken));

    blocker.Delete();
    TickAfter(engine, 60_000);
    await WaitForSnapshotAsync(engine);
    Assert.True(_board.Latest.Fleet.SnapshotAt > savedAt);
  }

  [Fact]
  public void A_damaged_snapshot_is_named_and_left_alone() {
    Directory.CreateDirectory(Path.GetDirectoryName(_directory.SnapshotPath)!);
    File.WriteAllText(_directory.SnapshotPath, "not a snapshot");
    var exception = Assert.Throws<InvalidDataException>(Open);
    Assert.Contains(_directory.SnapshotPath, exception.Message, StringComparison.Ordinal);
    Assert.Equal("not a snapshot", File.ReadAllText(_directory.SnapshotPath));
  }

  [Fact]
  public async Task Without_a_path_nothing_is_saved() {
    using var engine = Open(new SnapshotFile(null));
    TickAfter(engine, 60_000);
    await engine.FinishAsync();
    Assert.False(Directory.Exists(Path.GetDirectoryName(_directory.SnapshotPath)));
  }

  private FleetEngine Open()
    => Open(new SnapshotFile(_directory.SnapshotPath));

  private FleetEngine Open(SnapshotFile snapshot)
    => new(Options.Create(new FleetOptions()), _readings, _questions, _board, snapshot, _time,
      NullLogger<FleetEngine>.Instance);

  private void TickAfter(FleetEngine engine, int milliseconds) {
    _time.Advance(TimeSpan.FromMilliseconds(milliseconds));
    engine.Tick();
  }

  /// <summary>Goes on until the snapshot that is being written is published.</summary>
  private async Task WaitForSnapshotAsync(FleetEngine engine) {
    var before = _board.Latest.Fleet.SnapshotAt;
    for (var attempt = 0; attempt < 50 && _board.Latest.Fleet.SnapshotAt == before; attempt++) {
      await Task.Delay(20, TestContext.Current.CancellationToken).ConfigureAwait(false);
      TickAfter(engine, 1_000);
    }

    Assert.NotEqual(before, _board.Latest.Fleet.SnapshotAt);
  }
}
