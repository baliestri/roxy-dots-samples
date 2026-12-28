// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using CrowdSample.Measurement;
using Epidemic.Simulation;

namespace Epidemic;

/// <summary>Times the same epidemics in every mode.</summary>
public static class Benchmark {
  private readonly static TimeSpan _warmUpTime = TimeSpan.FromSeconds(3);
  private readonly static int[] _populations = [10_000, 100_000, 1_000_000];

  /// <summary>Writes a Markdown table, one row at a time.</summary>
  public static void Execute(int days, uint seed, TextWriter report) {
    report.WriteLine(string.Create(CultureInfo.InvariantCulture,
      $"{RuntimeInformation.OSDescription}, {Environment.ProcessorCount} logical processors, {RuntimeInformation.FrameworkDescription}, {days} days"));
    report.WriteLine();
    report.WriteLine("| Agents | Mode | Day median (ms) | Day p95 (ms) |");
    report.WriteLine("| ---: | --- | ---: | ---: |");
    WarmUp(seed);
    foreach (var agents in _populations)
      foreach (var mode in Enum.GetValues<SimulationMode>()) {
        var samples = Measure(mode, CreateSettings(agents, seed), days);
        report.WriteLine(string.Create(CultureInfo.InvariantCulture,
          $"| {agents:N0} | {mode} | {samples.Percentile(0.5):F2} | {samples.Percentile(0.95):F2} |"));
      }
  }

  /// <summary>
  ///   Runs every mode for a while without reporting it. The runtime starts with code that is quick to compile, and replaces
  ///   what runs often with optimized code in the background. Without this, the first cases would measure the slow code.
  /// </summary>
  private static void WarmUp(uint seed) {
    var start = Stopwatch.GetTimestamp();
    while (Stopwatch.GetElapsedTime(start) < _warmUpTime)
      foreach (var mode in Enum.GetValues<SimulationMode>())
        Measure(mode, CreateSettings(_populations[0], seed), 100);
  }

  private static EpidemicSettings CreateSettings(int agents, uint seed)
    => new(agents, seed, 0.4, 0.1, Mixing.Uniform);

  private static FrameSamples Measure(SimulationMode mode, EpidemicSettings settings, int days) {
    using var simulation = EpidemicSimulation.Create(mode, settings);
    var samples = new FrameSamples(days);
    for (var day = 0; day < days; day++) {
      var start = Stopwatch.GetTimestamp();
      simulation.Step();
      samples.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    return samples;
  }
}
