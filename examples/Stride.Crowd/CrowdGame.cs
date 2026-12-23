// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using CrowdSample.Drawing;
using CrowdSample.Measurement;
using CrowdSample.Simulation;
using Roxy.Entities.Stride;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Games;
using Stride.Graphics;
using Stride.Input;

namespace CrowdSample;

/// <summary>Owns the simulation and its drawing, and runs either the interactive sample or the benchmark.</summary>
public sealed class CrowdGame : Game {
  private const float BENCHMARK_STEP = 1f / 60;
  private const double HUD_INTERVAL_MS = 250;

  private readonly static int[] _counts = [1_000, 10_000, 50_000];
  private readonly static DrawingMode[] _modes = [DrawingMode.Crowd, DrawingMode.StrideEntities];

  private readonly BenchmarkOptions? _benchmark;
  private readonly FrameSamples _copies;
  private readonly FrameSamples _frames;
  private readonly List<BenchmarkResult> _results = [];
  private int _countIndex;
  private ICrowdDrawing? _drawing;
  private int _framesSinceLoad;
  private string[] _hud = [];
  private long _lastFrame;
  private long _lastHud;
  private int _modeIndex;
  private CrowdScene _scene = null!;
  private CrowdSimulation? _simulation;

  public CrowdGame(BenchmarkOptions? benchmark) {
    _benchmark = benchmark;
    var samples = benchmark?.MeasuredFrames ?? 240;
    _frames = new FrameSamples(samples);
    _copies = new FrameSamples(samples);
    GraphicsDeviceManager.PreferredBackBufferWidth = 1280;
    GraphicsDeviceManager.PreferredBackBufferHeight = 720;
    GraphicsDeviceManager.SynchronizeWithVerticalRetrace = false;
    IsFixedTimeStep = false;
    WindowMinimumUpdateRate.MinimumElapsedTime = TimeSpan.Zero;
    // By default the engine draws 15 frames per second while another window has the focus.
    TreatNotFocusedLikeMinimized = false;
  }

  /// <summary>Why the benchmark stopped, or null.</summary>
  public string? Failure { get; private set; }

  protected override void BeginRun() {
    base.BeginRun();
    Window.Title = "Roxy DOTS Crowd";
    // By default the engine only shows this text in debug builds.
    DebugTextSystem.Enabled = DebugTextSystem.Visible = _benchmark is null;
    _scene = new CrowdScene(this);
    Load();
  }

  protected override void Update(GameTime gameTime) {
    base.Update(gameTime);
    var now = Stopwatch.GetTimestamp();
    var frame = Stopwatch.GetElapsedTime(_lastFrame, now).TotalMilliseconds;
    _lastFrame = now;

    // The first frames include loading the crowd and compiling code and shaders.
    var warmUp = _benchmark?.WarmUpFrames ?? 10;
    if (_framesSinceLoad++ > warmUp) {
      _frames.Add(frame);
    }

    if (_frames.Count == _benchmark?.MeasuredFrames) {
      FinishCombination();
      return;
    }

    if (_benchmark is null) {
      HandleKeys();
    }

    _simulation!.Step(_benchmark is null ? (float)gameTime.Elapsed.TotalSeconds : BENCHMARK_STEP);

    var start = Stopwatch.GetTimestamp();
    _drawing!.Sync();
    if (_framesSinceLoad > warmUp) {
      _copies.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    // Drawing text costs time, so the benchmark shows none.
    if (_benchmark is null) {
      ShowHud(now);
    }
  }

  protected override void Destroy() {
    Unload();
    base.Destroy();
  }

  private void HandleKeys() {
    if (Input.IsKeyPressed(Keys.Escape)) {
      Exit();
    }
    else if (Input.IsKeyPressed(Keys.Space)) {
      _modeIndex = (_modeIndex + 1) % _modes.Length;
      Load();
    }
    else {
      for (var index = 0; index < _counts.Length; index++)
        if (Input.IsKeyPressed(Keys.D1 + index)) {
          _countIndex = index;
          Load();
        }
    }
  }

  private void Load() {
    Unload();
    _simulation = new CrowdSimulation(_counts[_countIndex]);
    _drawing = _modes[_modeIndex] switch {
      DrawingMode.Crowd => new InstancedDrawing(this, _simulation, _scene.Model),
      DrawingMode.StrideEntities => new EntityDrawing(this, _simulation, _scene.Model),
      var mode => throw new InvalidOperationException($"Unknown drawing mode '{mode}'.")
    };
    _scene.Frame(_simulation.HalfExtent);

    _frames.Clear();
    _copies.Clear();
    _framesSinceLoad = 0;
    _lastFrame = Stopwatch.GetTimestamp();
  }

  // The drawing reads the World, so it goes first.
  private void Unload() {
    _drawing?.Dispose();
    _drawing = null;
    _simulation?.Dispose();
    _simulation = null;
  }

  private void FinishCombination() {
    var count = _counts[_countIndex];
    if (_drawing!.VisibleCount != count) {
      Failure = $"{_modes[_modeIndex]} showed {_drawing.VisibleCount} of {count} walkers.";
      Exit();
      return;
    }

    _results.Add(new BenchmarkResult(_modes[_modeIndex].ToString(), count, _frames.Percentile(0.5),
      _frames.Percentile(0.95), _copies.Percentile(0.5)));

    _modeIndex = (_modeIndex + 1) % _modes.Length;
    if (_modeIndex == 0) {
      _countIndex++;
    }

    if (_countIndex < _counts.Length) {
      Load();
      return;
    }

    Console.WriteLine(BenchmarkReport.Format(DescribeEnvironment(), "Copy", _results));
    _countIndex = 0;
    _frames.Clear();
    Exit();
  }

  private void ShowHud(long now) {
    if (Stopwatch.GetElapsedTime(_lastHud, now).TotalMilliseconds > HUD_INTERVAL_MS) {
      _lastHud = now;
      _hud = [
        string.Create(CultureInfo.InvariantCulture, $"{_modes[_modeIndex]}, {_counts[_countIndex]:N0} walkers"),
        string.Create(CultureInfo.InvariantCulture,
          $"Frame: {_frames.Percentile(0.5):F2} ms median, {_frames.Percentile(0.95):F2} ms p95"),
        string.Create(CultureInfo.InvariantCulture, $"Copy: {_copies.Percentile(0.5):F2} ms median"),
        "Space: switch mode    1, 2, 3: 1,000, 10,000, 50,000 walkers    Esc: quit"
      ];
    }

    for (var line = 0; line < _hud.Length; line++) DebugTextSystem.Print(_hud[line], new Int2(16, 16 + line * 20));
  }

  private string DescribeEnvironment() {
    var buffer = GraphicsDevice.Presenter.BackBuffer;
    var engine = typeof(Game).Assembly.GetName().Version?.ToString(3);
    var package = typeof(CrowdRenderer<Walker>).Assembly.GetName().Version?.ToString(3);
    return $"{GraphicsDevice.Adapter.Description}, {RuntimeInformation.OSDescription}, " +
           $"{buffer.Width}x{buffer.Height}, Stride {engine}, {GraphicsDevice.Platform}, .NET {Environment.Version}, " +
           $"Roxy.Entities.Stride {package}";
  }
}
