// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Globalization;
using System.Runtime.CompilerServices;
using DeviceFleet.Fleet;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DeviceFleet.Service;

/// <summary>The HTTP API. No route touches the fleet: they use the queues and the board.</summary>
public static class FleetRoutes {
  private const int RETRY_SECONDS = 1;

  public static void MapFleet(this IEndpointRouteBuilder routes) {
    routes.MapPost("/readings", AddReadings);
    routes.MapGet("/fleet", (FleetBoard board) => TypedResults.Ok(board.Latest.Fleet));
    routes.MapGet("/alerts", (FleetBoard board) => TypedResults.Ok(board.Latest.Alerts));
    routes.MapGet("/devices/{device}", GetDeviceAsync);
    routes.MapGet("/events", (FleetBoard board, IHostApplicationLifetime lifetime, CancellationToken cancellationToken)
      =>
      TypedResults.ServerSentEvents(ReadPublicationsAsync(board, lifetime.ApplicationStopping, cancellationToken),
        "fleet"));
  }

  private static Results<Accepted, ValidationProblem, ProblemHttpResult> AddReadings(DeviceReading[] batch,
    ReadingQueue readings, HttpResponse response) {
    if (ReadingValidator.FindProblem(batch) is var (field, message)) {
      return TypedResults.ValidationProblem(
        new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] });
    }

    return readings.TryAdd(batch)
      ? TypedResults.Accepted((string?)null)
      : Unavailable(response, "Too many batches are waiting.");
  }

  private static async Task<Results<Ok<DeviceReport>, NotFound, ProblemHttpResult>> GetDeviceAsync(uint device,
    DeviceQuestions questions, HttpResponse response, CancellationToken cancellationToken) {
    if (!questions.TryAsk(device, out var answer)) {
      return Unavailable(response, "Too many questions are waiting.");
    }

    try {
      return await answer.WaitAsync(cancellationToken).ConfigureAwait(false) is { } state
        ? TypedResults.Ok(DeviceReport.From(state))
        : TypedResults.NotFound();
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) {
      return Unavailable(response, "The service is stopping.");
    }
  }

  /// <summary>Ends when the client leaves, or as soon as the service begins to stop, which would wait for it.</summary>
  private static async IAsyncEnumerable<FleetPublication> ReadPublicationsAsync(FleetBoard board,
    CancellationToken stopping, [EnumeratorCancellation] CancellationToken cancellationToken) {
    using var ending = CancellationTokenSource.CreateLinkedTokenSource(stopping, cancellationToken);
    while (true) {
      FleetPublication publication;
      try {
        publication = await board.WaitForNextAsync(ending.Token).ConfigureAwait(false);
      }
      catch (OperationCanceledException) {
        yield break;
      }

      yield return publication;
    }
  }

  private static ProblemHttpResult Unavailable(HttpResponse response, string detail) {
    response.Headers.RetryAfter = RETRY_SECONDS.ToString(CultureInfo.InvariantCulture);
    return TypedResults.Problem(detail, statusCode: StatusCodes.Status503ServiceUnavailable);
  }
}
