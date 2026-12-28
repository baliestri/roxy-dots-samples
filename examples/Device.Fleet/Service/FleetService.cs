// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Microsoft.Extensions.Options;

namespace DeviceFleet.Service;

/// <summary>Puts the service together.</summary>
public static class FleetService {
  // Enough for a full batch with long numbers.
  private const long MAXIMUM_BODY = 2_000_000;

  /// <param name="arguments">Configuration, such as <c>--Fleet:Workers=2</c>.</param>
  public static WebApplication Create(string[] arguments) {
    var builder = WebApplication.CreateBuilder(arguments);
    builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = MAXIMUM_BODY);
    builder.Services.ConfigureHttpJsonOptions(json =>
      json.SerializerOptions.TypeInfoResolverChain.Insert(0, FleetJson.Default));
    builder.Services.AddProblemDetails();
    builder.Services.AddOptions<FleetOptions>().BindConfiguration(FleetOptions.SECTION).ValidateDataAnnotations();
    builder.Services.AddOptions<SimulatorOptions>().BindConfiguration(SimulatorOptions.SECTION)
      .ValidateDataAnnotations();

    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddSingleton(services => new ReadingQueue(OptionsOf(services).PendingBatches));
    builder.Services.AddSingleton(new DeviceQuestions());
    builder.Services.AddSingleton<FleetBoard>();
    builder.Services.AddSingleton(services => CreateSnapshotFile(services, builder.Environment.ContentRootPath));
    builder.Services.AddSingleton<FleetEngine>();
    builder.Services.AddSingleton<FleetLoop>();

    // Services stop in the opposite order, after the server. The loop comes first to see everything that was accepted.
    builder.Services.AddHostedService(services => services.GetRequiredService<FleetLoop>());
    builder.Services.AddHostedService<Simulator>();

    var app = builder.Build();
    app.UseStatusCodePages();
    app.UseFileServer();
    app.MapFleet();
    return app;
  }

  private static FleetOptions OptionsOf(IServiceProvider services)
    => services.GetRequiredService<IOptions<FleetOptions>>().Value;

  private static SnapshotFile CreateSnapshotFile(IServiceProvider services, string root) {
    var path = OptionsOf(services).SnapshotPath;
    return new SnapshotFile(string.IsNullOrWhiteSpace(path) ? null : Path.GetFullPath(path, root));
  }
}
