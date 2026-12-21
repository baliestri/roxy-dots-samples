// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics;

namespace Roxy.Examples.Games.Core;

public sealed class GameHost : IDisposable {
  private readonly GameMetadata[] _catalog;
  private readonly Func<WorkerPool, IMiniGame>[] _factories;
  private readonly RenderBuffer _renderBuffer;
  private readonly WorkerPool _workers;
  private IMiniGame? _activeGame;
  private bool _disposed;
  private double _lastStepMs;

  public GameHost(params Func<WorkerPool, IMiniGame>[] factories) {
    ArgumentNullException.ThrowIfNull(factories);
    var desiredWorkers = WorkerPool.IsMultithreadingSupported
      ? Math.Clamp(Environment.ProcessorCount - 1, 0, 4)
      : 0;
    _workers = new WorkerPool(desiredWorkers);
    _renderBuffer = new RenderBuffer(2048);
    _factories = factories;
    _catalog = new GameMetadata[factories.Length];
    for (var i = 0; i < factories.Length; i++) {
      using var probe = factories[i](_workers);
      _catalog[i] = probe.Metadata;
    }

    if (_catalog.Length > 0) {
      SelectGame(_catalog[0].Id);
    }
  }

  public IReadOnlyList<GameMetadata> Catalog => _catalog;

  public string? ActiveGameId => _activeGame?.Metadata.Id;

  public bool IsPaused { get; set; }

  public string? LastError { get; private set; }

  public void Dispose() {
    if (_disposed) {
      return;
    }

    _disposed = true;
    _activeGame?.Dispose();
    _activeGame = null;
    _renderBuffer.Dispose();
    _workers.Dispose();
  }

  public bool SelectGame(string id) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    for (var i = 0; i < _catalog.Length; i++) {
      if (!string.Equals(_catalog[i].Id, id, StringComparison.Ordinal)) {
        continue;
      }

      _activeGame?.Dispose();
      _activeGame = null;
      _renderBuffer.Clear();
      LastError = null;
      IsPaused = false;
      _activeGame = _factories[i](_workers);
      return true;
    }

    return false;
  }

  public void StepAndRender(in InputFrame input, float deltaTime) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (_activeGame is null) {
      return;
    }

    var clampedDt = IsPaused ? 0f : Math.Clamp(deltaTime, 0f, 0.05f);
    var start = Stopwatch.GetTimestamp();
    try {
      if (!IsPaused) {
        _activeGame.Step(in input, clampedDt);
      }

      _renderBuffer.Clear();
      _activeGame.Render(_renderBuffer);
      LastError = null;
    }
    catch (Exception exception) {
      LastError = exception.Message;
      IsPaused = true;
    }

    _lastStepMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
  }

  public void TriggerAction(GameAction action, int argument = 0) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (_activeGame is null) {
      return;
    }

    try {
      if (action == GameAction.Reset) {
        var currentId = _activeGame.Metadata.Id;
        SelectGame(currentId);
        return;
      }

      _activeGame.TriggerAction(action, argument);
      LastError = null;
    }
    catch (Exception exception) {
      LastError = exception.Message;
      IsPaused = true;
    }
  }

  public ReadOnlySpan<byte> GetRenderBytes()
    => _renderBuffer.AsBytes();

  public int GetRenderCommandCount()
    => _renderBuffer.Count;

  public GameMetrics GetMetrics() {
    if (_activeGame is null) {
      return new GameMetrics {
        Workers = _workers.Workers,
        MultithreadingSupported = WorkerPool.IsMultithreadingSupported
      };
    }

    var metrics = _activeGame.GetMetrics();
    return new GameMetrics {
      EntityCount = metrics.EntityCount,
      ArchetypeCount = metrics.ArchetypeCount,
      ChunkCount = metrics.ChunkCount,
      NativeAllocatedBytes = metrics.NativeAllocatedBytes,
      CommandsPending = metrics.CommandsPending,
      TotalCommandsApplied = metrics.TotalCommandsApplied,
      LastSnapshotBytes = metrics.LastSnapshotBytes,
      Workers = _workers.Workers,
      MultithreadingSupported = WorkerPool.IsMultithreadingSupported,
      StepDurationMs = _lastStepMs,
      Score = metrics.Score,
      Status = LastError is null ? IsPaused ? "Paused" : metrics.Status : "Error",
      Detail = LastError ?? metrics.Detail
    };
  }
}
