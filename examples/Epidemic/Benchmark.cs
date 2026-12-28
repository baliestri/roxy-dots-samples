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
  private readonly static int[] _populations = [10_000, 100_000, 1_000_000];

  /// <summary>Writes a Markdown table, one row at a time.</summary>
  public static void Execute(int days, uint seed, TextWriter report) {
    report.WriteLine(string.Create(CultureInfo.InvariantCulture,
      $"{RuntimeInformation.OSDescription}, {Environment.ProcessorCount} logical processors, {RuntimeInformation.FrameworkDescription}, {days} days"));
    report.WriteLine();
    report.WriteLine("| Agents | Mode | Day median (ms) | Day p95 (ms) |");
    report.WriteLine("| ---: | --- | ---: | ---: |");
    foreach (var agents in _populations)
      foreach (var mode in Enum.GetValues<SimulationMode>()) {
        var settings = new EpidemicSettings(agents, seed, 0.4, 0.1, Mixing.Uniform);
        Measure(mode, settings, Math.Max(1, days / 4));
        var samples = Measure(mode, settings, days);
        report.WriteLine(string.Create(CultureInfo.InvariantCulture,
          $"| {agents:N0} | {mode} | {samples.Percentile(0.5):F2} | {samples.Percentile(0.95):F2} |"));
      }
  }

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
