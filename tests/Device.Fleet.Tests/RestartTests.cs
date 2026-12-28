// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Net;
using System.Net.Http.Json;
using DeviceFleet.Fleet;
using DeviceFleet.Service;

namespace DeviceFleet.Tests;

public sealed class RestartTests {
  private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

  [Fact]
  public async Task A_normal_stop_keeps_everything_that_was_accepted() {
    using var directory = new TemporaryDirectory();
    var path = $"--Fleet:SnapshotPath={directory.SnapshotPath}";

    // Nothing is applied before the stop, because the first tick is a minute away.
    await using (var server = await FleetServer.StartAsync(path, "--Fleet:TickMilliseconds=60000")) {
      for (var batch = 0; batch < 20; batch++) {
        DeviceReading[] readings = [.. Enumerable.Range(batch * 1_000 + 1, 1_000).Select(Reading)];
        using var response = await server.Client.PostAsJsonAsync("/readings", readings, Cancellation);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
      }

      await server.StopAsync();
      Assert.True(server.Loop.HasFinished);
    }

    await using var next = await FleetServer.StartAsync(path);
    var fleet = await next.Client.GetFromJsonAsync<FleetReport>("/fleet", Cancellation);
    Assert.Equal(20_000, fleet!.Devices);
    var last = await next.Client.GetFromJsonAsync<DeviceReport>("/devices/20000", Cancellation);
    Assert.Equal(21, last!.Temperature);
  }

  [Fact]
  public async Task A_stop_that_cannot_save_is_a_failure() {
    using var directory = new TemporaryDirectory();
    await using var server = await FleetServer.StartAsync($"--Fleet:SnapshotPath={directory.SnapshotPath}");
    Directory.CreateDirectory($"{directory.SnapshotPath}.tmp");
    await server.StopAsync();
    Assert.False(server.Loop.HasFinished);
  }

  private static DeviceReading Reading(int device)
    => new((uint)device, 21, 50);
}
