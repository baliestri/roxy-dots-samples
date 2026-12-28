// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Epidemic.Simulation;

namespace Epidemic.Tests;

public sealed class TheoryTests {
  [Fact]
  public void Uniform_mixing_follows_the_expected_values_of_the_SIR_model() {
    var settings = new EpidemicSettings(100_000, 42, 0.4, 0.1, Mixing.Uniform);
    using var simulation = new ObjectSimulation(settings);

    // k accounts for the infectious agents not being spread evenly between the cells on a given day.
    var k = 1 - Math.Exp(-settings.Beta / settings.Density);
    double susceptible = simulation.Totals.Susceptible;
    double infectious = simulation.Totals.Infectious;
    var (peak, peakDay) = (infectious, 0);
    var (expectedPeak, expectedPeakDay) = (infectious, 0);
    while (simulation.Totals.Infectious > 0) {
      simulation.Step();
      var infected = susceptible * (1 - Math.Exp(-infectious / settings.CellCount * k));
      var recovered = infectious * (1 - Math.Exp(-settings.Gamma));
      susceptible -= infected;
      infectious += infected - recovered;

      var totals = simulation.Totals;
      Assert.InRange(totals.Susceptible, susceptible - 3_000, susceptible + 3_000);
      Assert.InRange(totals.Infectious, infectious - 3_000, infectious + 3_000);
      if (totals.Infectious > peak) {
        (peak, peakDay) = (totals.Infectious, totals.Day);
      }

      if (infectious > expectedPeak) {
        (expectedPeak, expectedPeakDay) = (infectious, totals.Day);
      }
    }

    Assert.InRange(peakDay, expectedPeakDay - 2, expectedPeakDay + 2);
    Assert.InRange(simulation.Totals.Susceptible, susceptible - 500, susceptible + 500);
  }
}
