// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using DeviceFleet.Service;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DeviceFleet.Tests;

public sealed class FleetOptionsTests {
  [Fact]
  public async Task Both_configuration_files_have_the_defaults() {
    // The values that the other tests replace go back to what the file has.
    await using var app = FleetServer.Create("--Fleet:TickMilliseconds=100",
      "--Fleet:SnapshotPath=data/fleet.snapshot", "--Simulator:Enabled=true");
    CheckDefaults<FleetOptions>(app, FleetOptions.SECTION);
    CheckDefaults<SimulatorOptions>(app, SimulatorOptions.SECTION);
  }

  [Theory]
  [InlineData("Fleet:TickMilliseconds", "0")]
  [InlineData("Fleet:OfflineAfterSeconds", "0")]
  [InlineData("Fleet:MaximumDevices", "10000001")]
  [InlineData("Fleet:PendingBatches", "0")]
  [InlineData("Fleet:Workers", "-1")]
  [InlineData("Fleet:SnapshotSeconds", "0")]
  [InlineData("Fleet:SnapshotSeconds", "often")]
  public async Task A_wrong_value_is_refused_with_its_key(string key, string value) {
    await using var app = FleetServer.Create($"--{key}={value}");
    var exception = Assert.ThrowsAny<Exception>(() => app.Services.GetRequiredService<FleetLoop>());
    Assert.True(exception is OptionsValidationException or InvalidOperationException, exception.ToString());
    Assert.Contains(key, exception.Message, StringComparison.Ordinal);
  }

  [Theory]
  [InlineData("Simulator:Devices", "0")]
  [InlineData("Simulator:ReportSeconds", "0")]
  public async Task A_wrong_simulator_does_not_start(string key, string value) {
    await using var app = FleetServer.Create($"--{key}={value}");
    var exception = await Assert.ThrowsAsync<OptionsValidationException>(() =>
      app.StartAsync(TestContext.Current.CancellationToken));
    Assert.Contains(key, exception.Message, StringComparison.Ordinal);
  }

  private static void CheckDefaults<T>(WebApplication app, string section) where T : class, new() {
    Assert.Equivalent(new T(), app.Services.GetRequiredService<IOptions<T>>().Value, true);
    var example = File.ReadAllLines(Path.Combine(app.Environment.ContentRootPath, ".env.example"));
    foreach (var property in typeof(T).GetProperties()) {
      var value = app.Configuration[$"{section}:{property.Name}"];
      Assert.NotNull(value);
      Assert.Contains($"{section}__{property.Name}={value}", example, StringComparer.OrdinalIgnoreCase);
    }
  }
}
