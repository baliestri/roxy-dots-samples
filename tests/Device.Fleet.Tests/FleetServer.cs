// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Reflection;
using DeviceFleet.Service;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace DeviceFleet.Tests;

/// <summary>The real service, on a free port.</summary>
public sealed class FleetServer : IAsyncDisposable {
  private readonly static string _contentRoot = typeof(FleetServer).Assembly
    .GetCustomAttributes<AssemblyMetadataAttribute>()
    .Single(attribute => string.Equals(attribute.Key, "ContentRoot", StringComparison.Ordinal)).Value!;

  private readonly WebApplication _app;

  private FleetServer(WebApplication app) {
    _app = app;
    Loop = app.Services.GetRequiredService<FleetLoop>();
    Questions = app.Services.GetRequiredService<DeviceQuestions>();
    Client = new HttpClient();
  }

  public HttpClient Client { get; }
  public FleetLoop Loop { get; }
  public DeviceQuestions Questions { get; }

  public async ValueTask DisposeAsync() {
    Client.Dispose();
    await _app.StopAsync().ConfigureAwait(false);
    await _app.DisposeAsync().ConfigureAwait(false);
  }

  /// <summary>Creates the service without starting it. Later arguments win over the ones that every test uses.</summary>
  public static WebApplication Create(params string[] arguments)
    => FleetService.Create([
      $"--contentRoot={_contentRoot}",
      "--Urls=http://127.0.0.1:0",
      "--Logging:LogLevel:Default=None",
      "--Logging:LogLevel:Microsoft.AspNetCore=None",
      "--Fleet:TickMilliseconds=10",
      "--Fleet:SnapshotPath=",
      "--Simulator:Enabled=false",
      .. arguments
    ]);

  public static async Task<FleetServer> StartAsync(params string[] arguments) {
    var server = new FleetServer(Create(arguments));
    await server._app.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
    server.Client.BaseAddress = new Uri(server._app.Urls.Single());
    return server;
  }

  public Task StopAsync()
    => _app.StopAsync(TestContext.Current.CancellationToken);
}
