// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using CrowdSample.Drawing;
using CrowdSample.Measurement;
using CrowdSample.Simulation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Roxy.Entities;

namespace CrowdSample;

/// <summary>Owns the simulation and its drawing, and runs either the interactive sample or the benchmark.</summary>
public sealed class CrowdGame : Game {
  private const float BENCHMARK_STEP = 1f / 60;
  private const double TITLE_INTERVAL_MS = 250;

  private readonly static int[] _counts = [1_000, 10_000, 50_000];

  private readonly static SimulationMode[] _modes =
    [SimulationMode.Systems, SimulationMode.Parallel, SimulationMode.Objects];

  private readonly BenchmarkOptions? _benchmark;
  private readonly FrameSamples _frames;
  private readonly List<BenchmarkResult> _results = [];
  private readonly FrameSamples _updates;
  private SpriteCanvas _canvas = null!;
  private int _countIndex;
  private int _framesSinceLoad;
  private KeyboardState _keyboard;
  private long _lastFrame;
  private long _lastTitle;
  private int _modeIndex;
  private ICrowdSimulation? _simulation;

  public CrowdGame(BenchmarkOptions? benchmark) {
    _benchmark = benchmark;
    var samples = benchmark?.MeasuredFrames ?? 240;
    _frames = new FrameSamples(samples);
    _updates = new FrameSamples(samples);

    // The manager registers itself in the services of the game.
    _ = new GraphicsDeviceManager(this) {
      PreferredBackBufferWidth = Field.WIDTH,
      PreferredBackBufferHeight = Field.HEIGHT,
      SynchronizeWithVerticalRetrace = false
    };
    IsFixedTimeStep = false;
    IsMouseVisible = true;
    InactiveSleepTime = TimeSpan.Zero;
  }

  /// <summary>Why the benchmark stopped, or null.</summary>
  public string? Failure { get; private set; }

  protected override void LoadContent() {
    _canvas = new SpriteCanvas(GraphicsDevice);
    Load();
  }

  protected override void Update(GameTime gameTime) {
    base.Update(gameTime);
    var now = Stopwatch.GetTimestamp();
    var frame = Stopwatch.GetElapsedTime(_lastFrame, now).TotalMilliseconds;
    _lastFrame = now;

    // The first frames include loading the crowd and compiling code.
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

    var start = Stopwatch.GetTimestamp();
    _simulation!.Step(_benchmark is null ? (float)gameTime.ElapsedGameTime.TotalSeconds : BENCHMARK_STEP);
    if (_framesSinceLoad > warmUp) {
      _updates.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    // Changing the title costs time, so the benchmark does not.
    if (_benchmark is null &&
        Stopwatch.GetElapsedTime(_lastTitle, now).TotalMilliseconds > TITLE_INTERVAL_MS) {
      _lastTitle = now;
      ShowTitle();
    }
  }

  protected override void Draw(GameTime gameTime) {
    GraphicsDevice.Clear(Color.Black);
    if (_simulation is not null) {
      _canvas.Draw(_simulation);
    }

    base.Draw(gameTime);
  }

  protected override void UnloadContent() {
    _simulation?.Dispose();
    _simulation = null;
    _canvas.Dispose();
  }

  private void HandleKeys() {
    var previous = _keyboard;
    _keyboard = Keyboard.GetState();
    if (IsPressed(Keys.Escape)) {
      Exit();
    }
    else if (IsPressed(Keys.Space)) {
      _modeIndex = (_modeIndex + 1) % _modes.Length;
      Load();
    }
    else {
      for (var index = 0; index < _counts.Length; index++)
        if (IsPressed(Keys.D1 + index)) {
          _countIndex = index;
          Load();
        }
    }

    return;

    bool IsPressed(Keys key) {
      return _keyboard.IsKeyDown(key) && previous.IsKeyUp(key);
    }
  }

  private void Load() {
    _simulation?.Dispose();
    _simulation = _modes[_modeIndex] switch {
      SimulationMode.Systems => new SystemsSimulation(_counts[_countIndex], false),
      SimulationMode.Parallel => new SystemsSimulation(_counts[_countIndex], true),
      SimulationMode.Objects => new ObjectsSimulation(_counts[_countIndex]),
      var mode => throw new InvalidOperationException($"Unknown simulation mode '{mode}'.")
    };
    _frames.Clear();
    _updates.Clear();
    _framesSinceLoad = 0;
    _lastFrame = Stopwatch.GetTimestamp();
  }

  private void FinishCombination() {
    var count = _counts[_countIndex];
    if (_canvas.VisibleCount != count) {
      Failure = $"{_modes[_modeIndex]} showed {_canvas.VisibleCount} of {count} walkers.";
      Exit();
      return;
    }

    _results.Add(new BenchmarkResult(_modes[_modeIndex].ToString(), count, _frames.Percentile(0.5),
      _frames.Percentile(0.95), _updates.Percentile(0.5)));

    _modeIndex = (_modeIndex + 1) % _modes.Length;
    if (_modeIndex == 0) {
      _countIndex++;
    }

    if (_countIndex < _counts.Length) {
      Load();
      return;
    }

    Console.WriteLine(BenchmarkReport.Format(DescribeEnvironment(), "Update", _results));
    _countIndex = 0;
    _frames.Clear();
    Exit();
  }

  private void ShowTitle()
    => Window.Title = string.Create(CultureInfo.InvariantCulture,
      $"{_modes[_modeIndex]}, {_counts[_countIndex]:N0} walkers | frame {_frames.Percentile(0.5):F2} ms, p95 {_frames.Percentile(0.95):F2} ms | update {_updates.Percentile(0.5):F3} ms | Space: mode, 1-3: count, Esc: quit");

  private string DescribeEnvironment() {
    var framework = typeof(Game).Assembly.GetName();
    var size = GraphicsDevice.PresentationParameters;
    return $"{RuntimeInformation.OSDescription}, {size.BackBufferWidth}x{size.BackBufferHeight}, " +
           $"{framework.Name} {framework.Version?.ToString(3)}, .NET {Environment.Version}, " +
           $"Roxy.Entities {typeof(World).Assembly.GetName().Version?.ToString(3)}";
  }
}
