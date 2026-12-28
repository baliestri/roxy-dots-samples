// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using CrowdSample.Measurement;
using DeviceFleet.Fleet;
using DeviceFleet.Service;

namespace DeviceFleet.Benchmark;

/// <summary>Compares the World with a concurrent dictionary, in the two things that the service does all the time.</summary>
public static class FleetBenchmark {
  private const int BATCH = 1_000;
  private const int BATCHES_PER_PRODUCER = 100;
  private const int PRODUCERS = 4;
  private const long SECOND = 1_000;
  private const int WARM_UP = 3;

  private readonly static TimeSpan _warmUpTime = TimeSpan.FromSeconds(3);
  private readonly static int[] _populations = [10_000, 100_000, 1_000_000];

  // About one thread per physical core, with the calling thread.
  private readonly static int _workers = Math.Max(1, Environment.ProcessorCount / 2 - 1);

  /// <summary>Writes two Markdown tables, one row at a time.</summary>
  public static void Execute(int rounds, TextWriter report) {
    Write(report,
      $"{RuntimeInformation.OSDescription}, {Environment.ProcessorCount} logical processors, {RuntimeInformation.FrameworkDescription}, {rounds} rounds");
    report.WriteLine();
    Write(report, $"Ingestion, with {PRODUCERS} producers and batches of {BATCH:N0}:");
    report.WriteLine();
    report.WriteLine("| Devices | Fleet | Million readings per second (median) |");
    report.WriteLine("| ---: | --- | ---: |");
    WarmUp();
    foreach (var devices in _populations) MeasureIngestion(devices, rounds, report);

    report.WriteLine();
    report.WriteLine("Sweep, which evaluates, detects offline devices, and summarizes:");
    report.WriteLine();
    report.WriteLine("| Devices | Fleet | Median (ms) | p95 (ms) |");
    report.WriteLine("| ---: | --- | ---: | ---: |");
    foreach (var devices in _populations) MeasureSweep(devices, rounds, report);
  }

  /// <summary>
  ///   Runs everything for a while without reporting it. The runtime starts with code that is quick to compile, and replaces
  ///   what runs often with optimized code in the background. Without this, the first cases would measure the slow code.
  /// </summary>
  private static void WarmUp() {
    var start = Stopwatch.GetTimestamp();
    while (Stopwatch.GetElapsedTime(start) < _warmUpTime) {
      MeasureIngestion(_populations[0], 1, TextWriter.Null);
      MeasureSweep(_populations[0], 100, TextWriter.Null);
    }
  }

  private static void MeasureIngestion(int devices, int rounds, TextWriter report) {
    var limits = new FleetLimits(devices, 30 * SECOND);
    using var world = new WorldFleet(limits, 0, 0);
    using var dictionary = new DictionaryFleet(limits, 0);
    world.Apply(EveryDevice(devices), 0);
    dictionary.Apply(EveryDevice(devices), 0);

    var random = new Random(42);
    var batches = Enumerable.Range(0, PRODUCERS * BATCHES_PER_PRODUCER)
      .Select(_ => RandomReadings(random, devices, BATCH)).ToArray();
    var worldSamples = new FrameSamples(rounds);
    var dictionarySamples = new FrameSamples(rounds);

    // Taking turns gives both the same share of whatever else the machine is doing.
    for (var round = -WARM_UP; round < rounds; round++) {
      var worldTime = IngestThroughQueue(world, batches);
      var dictionaryTime = IngestDirectly(dictionary, batches);
      if (round >= 0) {
        worldSamples.Add(worldTime);
        dictionarySamples.Add(dictionaryTime);
      }
    }

    WriteIngestion("World, one thread behind a queue", worldSamples);
    WriteIngestion("Dictionary, written by the producers", dictionarySamples);
    return;

    void WriteIngestion(string fleet, FrameSamples samples) {
      Write(report,
        $"| {devices:N0} | {fleet} | {batches.Length * BATCH / samples.Percentile(0.5) / 1_000:F1} |");
    }
  }

  /// <summary>
  ///   Returns the milliseconds it takes. It is the way of the service, except that a producer waits when the queue is full
  ///   instead of giving up.
  /// </summary>
  private static double IngestThroughQueue(WorldFleet fleet, DeviceReading[][] batches) {
    var start = Stopwatch.GetTimestamp();
    var queue = Channel.CreateBounded<DeviceReading[]>(
      new BoundedChannelOptions(new FleetOptions().PendingBatches) { SingleReader = true });
    var producers = StartProducers(batches, batch =>
    {
      while (!queue.Writer.TryWrite(batch)) Thread.Yield();
    });
    for (var applied = 0; applied < batches.Length;)
      if (queue.Reader.TryRead(out var batch)) {
        fleet.Apply(batch, SECOND);
        applied++;
      }
      else {
        Thread.Yield();
      }

    Task.WaitAll(producers);
    return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
  }

  private static double IngestDirectly(DictionaryFleet fleet, DeviceReading[][] batches) {
    var start = Stopwatch.GetTimestamp();
    Task.WaitAll(StartProducers(batches, batch => fleet.Apply(batch, SECOND)));
    return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
  }

  private static Task[] StartProducers(DeviceReading[][] batches, Action<DeviceReading[]> send)
    => [
      .. Enumerable.Range(0, PRODUCERS).Select(producer => Task.Factory.StartNew(() =>
      {
        for (var index = producer; index < batches.Length; index += PRODUCERS) send(batches[index]);
      }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default))
    ];

  private static void MeasureSweep(int devices, int rounds, TextWriter report) {
    var limits = new FleetLimits(devices, 30 * SECOND);
    using var world = new WorldFleet(limits, 0, 0);
    using var parallel = new WorldFleet(limits, 0, _workers);
    using var dictionary = new DictionaryFleet(limits, 0);
    (string Name, IDeviceFleet Fleet, FrameSamples Samples)[] cases = [
      ("World", world, new FrameSamples(rounds)),
      (string.Create(CultureInfo.InvariantCulture, $"World, {_workers} workers"), parallel, new FrameSamples(rounds)),
      ("Dictionary", dictionary, new FrameSamples(rounds))
    ];
    foreach (var (_, fleet, _) in cases) fleet.Apply(EveryDevice(devices), 0);

    var random = new Random(42);
    for (var round = -WARM_UP; round < rounds; round++) {
      // One sweep per second, when each device reports every 10 seconds.
      var now = (round + WARM_UP + 1) * SECOND;
      var readings = RandomReadings(random, devices, devices / 10);
      foreach (var (_, fleet, samples) in cases) {
        fleet.Apply(readings, now);
        var start = Stopwatch.GetTimestamp();
        fleet.Evaluate(now);
        fleet.DetectOffline(now);
        fleet.Summarize();
        var time = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        fleet.TakeAlertChanges();
        if (round >= 0) {
          samples.Add(time);
        }
      }
    }

    foreach (var (name, _, samples) in cases)
      Write(report,
        $"| {devices:N0} | {name} | {samples.Percentile(0.5):F2} | {samples.Percentile(0.95):F2} |");
  }

  private static DeviceReading[] EveryDevice(int devices)
    => [.. Enumerable.Range(1, devices).Select(device => new DeviceReading((uint)device, 20, 90))];

  /// <summary>One reading in 100 is hot, so that alerts change as in a real fleet: seldom.</summary>
  private static DeviceReading[] RandomReadings(Random random, int devices, int count)
    => [
      .. Enumerable.Range(0, count).Select(_ => new DeviceReading((uint)random.Next(1, devices + 1),
        random.Next(100) == 0 ? 90 : 20 + random.NextSingle() * 10, 90))
    ];

  private static void Write(TextWriter report, FormattableString line)
    => report.WriteLine(line.ToString(CultureInfo.InvariantCulture));
}
