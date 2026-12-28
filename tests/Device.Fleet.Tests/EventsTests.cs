// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using DeviceFleet.Service;

namespace DeviceFleet.Tests;

public sealed class EventsTests {
  private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

  [Fact]
  public async Task A_subscriber_sees_the_simulated_devices_and_does_not_delay_the_stop() {
    await using var server = await FleetServer.StartAsync("--Simulator:Enabled=true", "--Simulator:Devices=500",
      "--Simulator:ReportSeconds=1");
    using var reader = new StreamReader(await server.Client.GetStreamAsync("/events", Cancellation));
    FleetPublication? publication = null;
    while (publication is not { Fleet.Devices: > 400 }) {
      Assert.Equal("event: fleet", await reader.ReadLineAsync(Cancellation));
      var data = await reader.ReadLineAsync(Cancellation);
      Assert.StartsWith("data: ", data, StringComparison.Ordinal);
      publication = JsonSerializer.Deserialize(data![6..], FleetJson.Default.FleetPublication);
      Assert.Equal("", await reader.ReadLineAsync(Cancellation));
    }

    var start = Stopwatch.GetTimestamp();
    await server.StopAsync();
    Assert.True(Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(10));
    Assert.True(server.Loop.HasFinished);
    await reader.ReadToEndAsync(Cancellation);
  }

  [Fact]
  public async Task What_the_simulator_cannot_queue_is_counted_as_ignored() {
    await using var server = await FleetServer.StartAsync("--Simulator:Enabled=true", "--Simulator:Devices=100000",
      "--Simulator:ReportSeconds=1", "--Fleet:TickMilliseconds=1500", "--Fleet:PendingBatches=1");
    FleetReport? fleet = null;
    for (var attempt = 0; attempt < 100 && fleet is not { Readings.Ignored: > 0 }; attempt++) {
      await Task.Delay(100, Cancellation);
      fleet = await server.Client.GetFromJsonAsync<FleetReport>("/fleet", Cancellation);
    }

    Assert.True(fleet!.Readings.Ignored > 0);
  }

  [Theory]
  [InlineData("/", "text/html")]
  [InlineData("/fleet.css", "text/css")]
  [InlineData("/fleet.js", "text/javascript")]
  public async Task The_page_is_served(string path, string type) {
    await using var server = await FleetServer.StartAsync();
    using var response = await server.Client.GetAsync(path, Cancellation);
    Assert.True(response.IsSuccessStatusCode);
    Assert.Equal(type, response.Content.Headers.ContentType?.MediaType);
  }
}
