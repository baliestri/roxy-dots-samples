// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DeviceFleet.Service;

namespace DeviceFleet.Tests;

public sealed class FleetRoutesTests {
  private const string VALID = """[{"device":17,"temperature":21.5,"battery":88}]""";

  private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

  [Fact]
  public async Task An_accepted_reading_reaches_the_device() {
    await using var server = await FleetServer.StartAsync();
    using var accepted = await PostAsync(server, VALID);
    Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);

    var device = await server.Client.GetFromJsonAsync<DeviceReport>("/devices/17", Cancellation);
    Assert.NotNull(device);
    Assert.Equal((17u, 21.5f, 88f), (device.Device, device.Temperature, device.Battery));
    Assert.Empty(device.Alerts);
    Assert.Null(device.AlertsAt);
  }

  [Fact]
  public async Task An_unknown_device_is_not_found() {
    await using var server = await FleetServer.StartAsync();
    using var response = await server.Client.GetAsync("/devices/99", Cancellation);
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Theory]
  [InlineData("[]", "readings")]
  [InlineData("""[{"device":0,"temperature":20,"battery":50}]""", "[0].device")]
  [InlineData("""[{"device":1,"temperature":20,"battery":50},{"device":1,"temperature":200.1,"battery":50}]""",
    "[1].temperature")]
  [InlineData("""[{"device":1,"temperature":-100.1,"battery":50}]""", "[0].temperature")]
  [InlineData("""[{"device":1,"temperature":20,"battery":-0.1}]""", "[0].battery")]
  [InlineData("""[{"device":1,"temperature":20,"battery":100.1}]""", "[0].battery")]
  public async Task An_invalid_batch_is_rejected_with_the_first_problem(string batch, string field) {
    await using var server = await FleetServer.StartAsync();
    using var response = await PostAsync(server, batch);
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
    Assert.Equal(field, Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name);
    using var unknown = await server.Client.GetAsync("/devices/1", Cancellation);
    Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
  }

  [Theory]
  [InlineData("[{")]
  [InlineData("null")]
  [InlineData("""[{"device":1,"battery":50}]""")]
  [InlineData("""[{"device":-1,"temperature":20,"battery":50}]""")]
  public async Task What_is_not_a_batch_is_rejected(string body) {
    await using var server = await FleetServer.StartAsync();
    using var response = await PostAsync(server, body);
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Theory]
  [InlineData(10_000, HttpStatusCode.Accepted)]
  [InlineData(10_001, HttpStatusCode.BadRequest)]
  [InlineData(60_000, HttpStatusCode.RequestEntityTooLarge)]
  public async Task A_batch_has_a_limit(int readings, HttpStatusCode expected) {
    await using var server = await FleetServer.StartAsync();
    var reading = VALID.Trim('[', ']');
    using var response = await PostAsync(server, $"[{string.Join(',', Enumerable.Repeat(reading, readings))}]");
    Assert.Equal(expected, response.StatusCode);
  }

  [Fact]
  public async Task A_full_queue_asks_to_retry() {
    await using var server = await FleetServer.StartAsync("--Fleet:TickMilliseconds=60000", "--Fleet:PendingBatches=1");
    using var first = await PostAsync(server, VALID);
    using var second = await PostAsync(server, VALID);
    Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
    Assert.Equal(HttpStatusCode.ServiceUnavailable, second.StatusCode);
    Assert.Equal(TimeSpan.FromSeconds(1), second.Headers.RetryAfter?.Delta);
  }

  [Fact]
  public async Task Without_the_loop_nobody_waits_for_an_answer() {
    await using var server = await FleetServer.StartAsync("--Fleet:TickMilliseconds=60000");
    var waiting = server.Client.GetAsync("/devices/1", Cancellation);
    await Task.Delay(200, Cancellation);
    server.Questions.Close();
    using var canceled = await waiting;
    using var refused = await server.Client.GetAsync("/devices/1", Cancellation);
    Assert.Equal(HttpStatusCode.ServiceUnavailable, canceled.StatusCode);
    Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
  }

  [Fact]
  public async Task The_summary_and_the_alerts_are_published() {
    await using var server = await FleetServer.StartAsync();
    using var accepted = await PostAsync(server, """[{"device":1,"temperature":90,"battery":10}]""");
    FleetReport? fleet = null;
    for (var attempt = 0; attempt < 100 && fleet is not { Devices: 1 }; attempt++) {
      await Task.Delay(50, Cancellation);
      fleet = await server.Client.GetFromJsonAsync<FleetReport>("/fleet", Cancellation);
    }

    Assert.Equal((1, 1, 90), (fleet!.Devices, fleet.Online, fleet.Temperature?.Mean));
    var alerts = await server.Client.GetFromJsonAsync<AlertReport>("/alerts", Cancellation);
    Assert.Equal((1, 1, 0), (alerts!.Active.HighTemperature, alerts.Active.LowBattery, alerts.Active.Offline));
    Assert.Equal(["highTemperature", "lowBattery"], Assert.Single(alerts.Recent).Alerts);
  }

  [Fact]
  public async Task Another_host_name_is_refused() {
    await using var server = await FleetServer.StartAsync();
    using var request = new HttpRequestMessage(HttpMethod.Get, "/fleet");
    request.Headers.Host = "example.com";
    using var response = await server.Client.SendAsync(request, Cancellation);
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  private static async Task<HttpResponseMessage> PostAsync(FleetServer server, string body) {
    using var request = new HttpRequestMessage(HttpMethod.Post, "/readings");
    request.Content = new StringContent(body, Encoding.UTF8, "application/json");

    // Otherwise a refusal can close the connection while the body is still being sent.
    request.Headers.ExpectContinue = true;
    return await server.Client.SendAsync(request, Cancellation).ConfigureAwait(false);
  }
}
