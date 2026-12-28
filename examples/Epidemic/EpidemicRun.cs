// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics;
using System.Globalization;
using CrowdSample.Measurement;
using Epidemic.Output;
using Epidemic.Simulation;

namespace Epidemic;

/// <summary>Simulates one epidemic, and reports it.</summary>
public static class EpidemicRun {
  public static void Execute(EpidemicOptions options, TextWriter report) {
    var settings = options.Settings;
    report.WriteLine(string.Create(CultureInfo.InvariantCulture,
      $"Agents {settings.Agents:N0}, map {settings.Side} x {settings.Side}, seed {settings.Seed}, beta {settings.Beta}, gamma {settings.Gamma}, {settings.Mixing} mixing, {options.Mode} mode"));

    using var simulation = EpidemicSimulation.Create(options.Mode, settings);
    using var files = options.Output is null ? null : new EpidemicFiles(options.Output, settings.Side);
    var map = files is null ? [] : new CellTotals[settings.CellCount];
    var samples = new FrameSamples(options.Days);
    var peak = simulation.Totals;
    WriteDay();

    while (!IsOver()) {
      var start = Stopwatch.GetTimestamp();
      simulation.Step();
      samples.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
      if (simulation.Totals.Infectious > peak.Infectious) {
        peak = simulation.Totals;
      }

      WriteDay();
    }

    var last = simulation.Totals;
    report.WriteLine(string.Create(CultureInfo.InvariantCulture,
      $"Peak: {Share(peak.Infectious):P1} infectious on day {peak.Day}"));
    report.WriteLine(string.Create(CultureInfo.InvariantCulture,
      $"Ever infected: {Share(settings.Agents - last.Susceptible):P1} in {last.Day} days, with {last.Infectious:N0} still infectious"));
    report.WriteLine(string.Create(CultureInfo.InvariantCulture,
      $"Time per day: median {samples.Percentile(0.5):F2} ms, p95 {samples.Percentile(0.95):F2} ms"));
    if (options.Output is not null) {
      report.WriteLine($"Files: {Path.GetFullPath(options.Output)}");
    }

    return;

    bool IsOver() {
      return simulation.Totals.Infectious == 0 || simulation.Totals.Day == options.Days;
    }

    double Share(int agents) {
      return (double)agents / settings.Agents;
    }

    void WriteDay() {
      if (files is null) {
        return;
      }

      files.WriteTotals(simulation.Totals);
      if (simulation.Totals.Day % options.ImageInterval == 0 ||
          IsOver()) {
        simulation.CopyMap(map);
        files.WriteMap(simulation.Totals.Day, map);
      }
    }
  }
}
