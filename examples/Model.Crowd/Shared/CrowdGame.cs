// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using CrowdSample.Drawing;
using CrowdSample.Measurement;
using CrowdSample.Simulation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Roxy.Entities;

namespace CrowdSample;

/// <summary>Owns the simulation and its drawing, and runs either the interactive sample or the benchmark.</summary>
public sealed class CrowdGame : Game {
  private const float BENCHMARK_STEP = 1f / 60;
  private const double TITLE_INTERVAL_MS = 250;

  private readonly static int[] _counts = [1_000, 10_000, 50_000];

  private readonly static DrawingMode[] _modes = [DrawingMode.Instanced, DrawingMode.DrawCalls];

  private readonly BenchmarkOptions? _benchmark;
  private readonly FrameSamples _draws;
  private readonly FrameSamples _frames;
  private readonly List<BenchmarkResult> _results = [];
  private int _countIndex;
  private ICrowdDrawing? _drawing;
  private int _framesSinceLoad;
  private KeyboardState _keyboard;
  private long _lastFrame;
  private long _lastTitle;
  private BoxMesh _mesh = null!;
  private int _modeIndex;
  private Pose[] _poses = [];
  private Matrix _projection;
  private CrowdSimulation? _simulation;
  private Matrix _view;
  private int _visibleCount;

  public CrowdGame(BenchmarkOptions? benchmark) {
    _benchmark = benchmark;
    var samples = benchmark?.MeasuredFrames ?? 240;
    _frames = new FrameSamples(samples);
    _draws = new FrameSamples(samples);

    // The manager registers itself in the services of the game.
    _ = new GraphicsDeviceManager(this) {
      PreferredBackBufferWidth = 1280,
      PreferredBackBufferHeight = 720,
      // Instancing needs it.
      GraphicsProfile = GraphicsProfile.HiDef,
      SynchronizeWithVerticalRetrace = false
    };
    IsFixedTimeStep = false;
    IsMouseVisible = true;
    InactiveSleepTime = TimeSpan.Zero;
  }

  /// <summary>Why the benchmark stopped, or null.</summary>
  public string? Failure { get; private set; }

  // The first frames include loading the crowd and compiling code.
  private int WarmUpFrames => _benchmark?.WarmUpFrames ?? 10;

  protected override void LoadContent() {
    _mesh = new BoxMesh(GraphicsDevice);
    Load();
  }

  protected override void Update(GameTime gameTime) {
    base.Update(gameTime);
    var now = Stopwatch.GetTimestamp();
    var frame = Stopwatch.GetElapsedTime(_lastFrame, now).TotalMilliseconds;
    _lastFrame = now;

    if (_framesSinceLoad++ > WarmUpFrames) {
      _frames.Add(frame);
    }

    if (_frames.Count == _benchmark?.MeasuredFrames) {
      FinishCombination();
      return;
    }

    if (_benchmark is null) {
      HandleKeys();
    }

    _simulation!.Step(_benchmark is null ? (float)gameTime.ElapsedGameTime.TotalSeconds : BENCHMARK_STEP);

    // Changing the title costs time, so the benchmark does not.
    if (_benchmark is null &&
        Stopwatch.GetElapsedTime(_lastTitle, now).TotalMilliseconds > TITLE_INTERVAL_MS) {
      _lastTitle = now;
      ShowTitle();
    }
  }

  protected override void Draw(GameTime gameTime) {
    GraphicsDevice.Clear(new Color(30, 34, 42));
    GraphicsDevice.BlendState = BlendState.Opaque;
    GraphicsDevice.DepthStencilState = DepthStencilState.Default;
    GraphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
    if (_simulation is not null &&
        _drawing is not null) {
      var start = Stopwatch.GetTimestamp();
      _visibleCount = _simulation.CopyPoses(_poses);
      _drawing.Draw(_poses, _visibleCount, _view, _projection);
      if (_framesSinceLoad > WarmUpFrames) {
        _draws.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
      }
    }

    base.Draw(gameTime);
  }

  protected override void UnloadContent() {
    Unload();
    _mesh.Dispose();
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
    Unload();
    _simulation = new CrowdSimulation(_counts[_countIndex]);
    _poses = new Pose[_simulation.Count];
    _drawing = _modes[_modeIndex] switch {
      DrawingMode.Instanced => new InstancedDrawing(GraphicsDevice, _mesh, _simulation.Count),
      DrawingMode.DrawCalls => new DrawCallsDrawing(GraphicsDevice, _mesh),
      var mode => throw new InvalidOperationException($"Unknown drawing mode '{mode}'.")
    };

    var half = _simulation.HalfExtent;
    _view = Matrix.CreateLookAt(new Vector3(0, half * 1.1f, half * 1.6f), Vector3.Zero, Vector3.Up);
    _projection =
      Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, GraphicsDevice.Viewport.AspectRatio, 1, 2_000);

    _frames.Clear();
    _draws.Clear();
    _framesSinceLoad = 0;
    _lastFrame = Stopwatch.GetTimestamp();
  }

  private void Unload() {
    _drawing?.Dispose();
    _drawing = null;
    _simulation?.Dispose();
    _simulation = null;
  }

  private void FinishCombination() {
    var count = _counts[_countIndex];
    if (_visibleCount != count) {
      Failure = $"{_modes[_modeIndex]} showed {_visibleCount} of {count} walkers.";
      Exit();
      return;
    }

    _results.Add(new BenchmarkResult(_modes[_modeIndex].ToString(), count, _frames.Percentile(0.5),
      _frames.Percentile(0.95), _draws.Percentile(0.5)));

    _modeIndex = (_modeIndex + 1) % _modes.Length;
    if (_modeIndex == 0) {
      _countIndex++;
    }

    if (_countIndex < _counts.Length) {
      Load();
      return;
    }

    Console.WriteLine(BenchmarkReport.Format(DescribeEnvironment(), "Draw", _results));
    _countIndex = 0;
    _frames.Clear();
    Exit();
  }

  private void ShowTitle()
    => Window.Title = string.Create(CultureInfo.InvariantCulture,
      $"{_modes[_modeIndex]}, {_counts[_countIndex]:N0} walkers | frame {_frames.Percentile(0.5):F2} ms, p95 {_frames.Percentile(0.95):F2} ms | draw {_draws.Percentile(0.5):F2} ms | Space: mode, 1-3: count, Esc: quit");

  private string DescribeEnvironment() {
    var framework = typeof(Game).Assembly.GetName();
    var size = GraphicsDevice.PresentationParameters;
    return $"{RuntimeInformation.OSDescription}, {size.BackBufferWidth}x{size.BackBufferHeight}, " +
           $"{framework.Name} {framework.Version?.ToString(3)}, .NET {Environment.Version}, " +
           $"Roxy.Entities {typeof(World).Assembly.GetName().Version?.ToString(3)}";
  }
}
