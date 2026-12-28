// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Epidemic.Simulation;

namespace Epidemic;

/// <summary>What the arguments ask for.</summary>
/// <param name="Settings">The epidemic to simulate. The benchmark uses only its seed.</param>
/// <param name="Days">The most days to simulate.</param>
/// <param name="Mode">How to simulate it.</param>
/// <param name="Output">The directory for the files, or null to write none.</param>
/// <param name="ImageInterval">The days between two images.</param>
/// <param name="IsBenchmark">Whether to compare the modes instead.</param>
public sealed record EpidemicOptions(
  EpidemicSettings Settings,
  int Days,
  SimulationMode Mode,
  string? Output,
  int ImageInterval,
  bool IsBenchmark) {
  private const string AGENTS = "--agents";
  private const string BENCHMARK = "--benchmark";
  private const string BETA = "--beta";
  private const string DAYS = "--days";
  private const string GAMMA = "--gamma";
  private const string IMAGES = "--images";
  private const string MIXING = "--mixing";
  private const string MODE = "--mode";
  private const string OUTPUT = "--output";
  private const string SEED = "--seed";

  private readonly static string[] _names =
    [AGENTS, BENCHMARK, BETA, DAYS, GAMMA, IMAGES, MIXING, MODE, OUTPUT, SEED];

  /// <summary>Reads the arguments after <c>--</c>. On failure, <paramref name="error" /> says why in one line.</summary>
  public static bool TryParse(IEnumerable<string> arguments, [NotNullWhen(true)] out EpidemicOptions? options,
    [NotNullWhen(false)] out string? error) {
    options = null;
    var values = new Dictionary<string, string>(StringComparer.Ordinal);
    error = Split(arguments, values) ?? CheckCombination(values);
    if (error is not null) {
      return false;
    }

    var reader = new ValueReader(values);
    var isBenchmark = values.ContainsKey(BENCHMARK);
    var settings = new EpidemicSettings(
      reader.Integer(AGENTS, 1_000_000, 1_000, 10_000_000),
      reader.Seed(SEED, 42),
      reader.Rate(BETA, 0.4),
      reader.Rate(GAMMA, 0.1),
      reader.Choice(MIXING, Mixing.Local, ("local", Mixing.Local), ("uniform", Mixing.Uniform)));
    var parsed = new EpidemicOptions(
      settings,
      reader.Integer(DAYS, isBenchmark ? 120 : 1_000, 1, 10_000),
      reader.Choice(MODE, SimulationMode.Parallel, ("systems", SimulationMode.Systems),
        ("parallel", SimulationMode.Parallel), ("objects", SimulationMode.Objects)),
      values.GetValueOrDefault(OUTPUT),
      reader.Integer(IMAGES, 30, 1, int.MaxValue),
      isBenchmark);

    error = reader.Error;
    if (error is not null) {
      return false;
    }

    options = parsed;
    return true;
  }

  private static string? Split(IEnumerable<string> arguments, Dictionary<string, string> values) {
    foreach (var argument in arguments) {
      var separator = argument.IndexOf('=', StringComparison.Ordinal);
      var name = separator < 0 ? argument : argument[..separator];
      if (!_names.Contains(name, StringComparer.Ordinal)) {
        return $"Unknown argument '{argument}'.";
      }

      // Only the benchmark has no value.
      var isFlag = string.Equals(name, BENCHMARK, StringComparison.Ordinal);
      if (isFlag != separator < 0 ||
          separator == argument.Length - 1) {
        return isFlag ? $"'{name}' takes no value." : $"'{name}' needs a value, as in '{name}=<value>'.";
      }

      if (!values.TryAdd(name, argument[(separator + 1)..])) {
        return $"'{name}' is repeated.";
      }
    }

    return null;
  }

  private static string? CheckCombination(Dictionary<string, string> values) {
    if (values.ContainsKey(BENCHMARK) &&
        values.Keys.FirstOrDefault(name => name is not (BENCHMARK or DAYS or SEED)) is { } extra) {
      return $"'{extra}' cannot be used with '{BENCHMARK}'.";
    }

    return values.ContainsKey(IMAGES) && !values.ContainsKey(OUTPUT) ? $"'{IMAGES}' needs '{OUTPUT}'." : null;
  }

  /// <summary>Reads values, and keeps the first error.</summary>
  private sealed class ValueReader(Dictionary<string, string> values) {
    public string? Error { get; private set; }

    public int Integer(string name, int fallback, int minimum, int maximum) {
      if (!values.TryGetValue(name, out var text)) {
        return fallback;
      }

      if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) &&
          value >= minimum &&
          value <= maximum) {
        return value;
      }

      return Fail(name, text,
        string.Create(CultureInfo.InvariantCulture, $"a whole number from {minimum} to {maximum}"), fallback);
    }

    public uint Seed(string name, uint fallback) {
      if (!values.TryGetValue(name, out var text)) {
        return fallback;
      }

      return uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
        ? value
        : Fail(name, text, string.Create(CultureInfo.InvariantCulture, $"a whole number from 0 to {uint.MaxValue}"),
          fallback);
    }

    public double Rate(string name, double fallback) {
      if (!values.TryGetValue(name, out var text)) {
        return fallback;
      }

      return double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) &&
             value is >= 0 and <= 10
        ? value
        : Fail(name, text, "a number from 0 to 10", fallback);
    }

    public T Choice<T>(string name, T fallback, params ReadOnlySpan<(string Text, T Value)> choices) {
      if (!values.TryGetValue(name, out var text)) {
        return fallback;
      }

      var names = new List<string>();
      foreach (var choice in choices) {
        if (string.Equals(choice.Text, text, StringComparison.Ordinal)) {
          return choice.Value;
        }

        names.Add(choice.Text);
      }

      return Fail(name, text, $"one of {string.Join(", ", names)}", fallback);
    }

    private T Fail<T>(string name, string text, string expected, T fallback) {
      Error ??= $"'{name}' must be {expected}, not '{text}'.";
      return fallback;
    }
  }
}
