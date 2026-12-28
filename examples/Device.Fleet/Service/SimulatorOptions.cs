// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;

namespace DeviceFleet.Service;

/// <summary>The <c>Simulator</c> section of the configuration.</summary>
[SuppressMessage("ReSharper", "AutoPropertyCanBeMadeGetOnly.Global", Justification = "The configuration sets it.")]
public sealed class SimulatorOptions {
  public const string SECTION = "Simulator";

  private const string OUT_OF_RANGE = $"{SECTION}:{{0}} must be from {{1}} to {{2}}.";

  public bool Enabled { get; set; } = true;

  [Range(1, 10_000_000, ErrorMessage = OUT_OF_RANGE)]
  public int Devices { get; set; } = 100_000;

  /// <summary>The time between two readings of a device.</summary>
  [Range(1, 86_400, ErrorMessage = OUT_OF_RANGE)]
  public int ReportSeconds { get; set; } = 10;
}
