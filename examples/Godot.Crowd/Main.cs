// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics;
using System.Globalization;
using CrowdSample.Drawing;
using CrowdSample.Measurement;
using CrowdSample.Simulation;
using Godot;
using Roxy.Entities.Godot;
using Environment = System.Environment;

namespace CrowdSample;

/// <summary>Owns the simulation and its drawing, and runs either the interactive sample or the benchmark.</summary>
public partial class Main : Node3D {
  private const float BENCHMARK_STEP = 1f / 60;
  private const double HUD_INTERVAL_MS = 250;

  private readonly static int[] _counts = [1_000, 10_000, 50_000];
  private readonly static DrawingMode[] _modes = [DrawingMode.Crowd, DrawingMode.Nodes];

  private readonly List<BenchmarkResult> _results = [];
  private BenchmarkOptions? _benchmark;
  private FrameSamples _copies = null!;
  private int _countIndex;
  private ICrowdDrawing? _drawing;
  private FrameSamples _frames = null!;
  private int _framesSinceLoad;
  private long _lastFrame;
  private long _lastHud;
  private BoxMesh _mesh = null!;
  private int _modeIndex;
  private CrowdSimulation? _simulation;
  private Label _text = null!;

  public override void _Ready() {
    _text = GetNode<Label>("Hud/Text");
    _mesh = new BoxMesh {
      Size = new Vector3(0.6f, 1.6f, 0.6f),
      Material = new StandardMaterial3D { AlbedoColor = new Color(0.95f, 0.55f, 0.25f) }
    };

    // The interactive sample uses the same uncapped frame rate, so its numbers mean the same.
    DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
    Engine.MaxFps = 0;

    try {
      _benchmark = BenchmarkOptions.Parse(OS.GetCmdlineUserArgs());
    }
    catch (ArgumentException exception) {
      GD.PrintErr(exception.Message);
      SetProcess(false);
      GetTree().Quit(1);
      return;
    }

    var samples = _benchmark?.MeasuredFrames ?? 240;
    _frames = new FrameSamples(samples);
    _copies = new FrameSamples(samples);
    Load();
  }

  public override void _Process(double delta) {
    var now = Stopwatch.GetTimestamp();
    var frame = Stopwatch.GetElapsedTime(_lastFrame, now).TotalMilliseconds;
    _lastFrame = now;

    // The first frames include loading the crowd and compiling code.
    if (_framesSinceLoad++ > (_benchmark?.WarmUpFrames ?? 10)) {
      _frames.Add(frame);
    }

    if (_benchmark is { } options &&
        _frames.Count == options.MeasuredFrames) {
      FinishCombination();
      return;
    }

    _simulation!.Step(_benchmark is null ? (float)delta : BENCHMARK_STEP);

    var start = Stopwatch.GetTimestamp();
    _drawing!.Sync();
    if (_framesSinceLoad > (_benchmark?.WarmUpFrames ?? 10)) {
      _copies.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    // Updating text costs time, so the benchmark shows none.
    if (_benchmark is null &&
        Stopwatch.GetElapsedTime(_lastHud, now).TotalMilliseconds > HUD_INTERVAL_MS) {
      _lastHud = now;
      ShowHud();
    }
  }

  public override void _UnhandledKeyInput(InputEvent @event) {
    if (_benchmark is not null ||
        @event is not InputEventKey { Pressed: true, Echo: false } key) {
      return;
    }

    switch (key.Keycode) {
      case Key.Space:
        _modeIndex = (_modeIndex + 1) % _modes.Length;
        break;
      case Key.Key1 or Key.Key2 or Key.Key3:
        _countIndex = (int)(key.Keycode - Key.Key1);
        break;
      case Key.Escape:
        GetTree().Quit();
        return;
      default:
        return;
    }

    Load();
  }

  public override void _ExitTree()
    => Unload();

  private void Load() {
    Unload();
    _simulation = new CrowdSimulation(_counts[_countIndex]);
    _drawing = _modes[_modeIndex] switch {
      DrawingMode.Crowd => new MultiMeshDrawing(this, _simulation, _mesh),
      DrawingMode.Nodes => new NodeDrawing(this, _simulation, _mesh),
      var mode => throw new InvalidOperationException($"Unknown drawing mode '{mode}'.")
    };

    var half = _simulation.HalfExtent;
    GetNode<Camera3D>("Camera").LookAtFromPosition(new Vector3(0, half * 1.1f, half * 1.6f), Vector3.Zero);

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
      GD.PrintErr($"{_modes[_modeIndex]} showed {_drawing.VisibleCount} of {count} entities.");
      SetProcess(false);
      GetTree().Quit(1);
      return;
    }

    _results.Add(new BenchmarkResult(_modes[_modeIndex].ToString(), count, _frames.Percentile(0.5),
      _frames.Percentile(0.95),
      _copies.Percentile(0.5)));

    _modeIndex = (_modeIndex + 1) % _modes.Length;
    if (_modeIndex == 0) {
      _countIndex++;
    }

    if (_countIndex < _counts.Length) {
      Load();
      return;
    }

    GD.Print(BenchmarkReport.Format(DescribeEnvironment(), "Copy", _results));
    SetProcess(false);
    GetTree().Quit();
  }

  private void ShowHud()
    => _text.Text = string.Create(CultureInfo.InvariantCulture,
      $"""
      {_modes[_modeIndex]}, {_counts[_countIndex]:N0} entities
      Frame: {_frames.Percentile(0.5):F2} ms median, {_frames.Percentile(0.95):F2} ms p95
      Copy: {_copies.Percentile(0.5):F2} ms median

      Space: switch mode    1, 2, 3: 1,000, 10,000, 50,000 entities    Esc: quit
      """);

  private static string DescribeEnvironment() {
    var size = DisplayServer.WindowGetSize();
    var adapter = RenderingServer.GetVideoAdapterName();
    var package = typeof(CrowdRenderer<Walker>).Assembly.GetName().Version?.ToString(3);
    return $"{OS.GetProcessorName()}, {(adapter.Length == 0 ? "no GPU" : adapter)}, {OS.GetName()}, " +
           $"{size.X}x{size.Y}, Godot {Engine.GetVersionInfo()["string"]}, " +
           $"{RenderingServer.GetCurrentRenderingMethod()}, .NET {Environment.Version}, " +
           $"Roxy.Entities.Godot {package}";
  }
}
