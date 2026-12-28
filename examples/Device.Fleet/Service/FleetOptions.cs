// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using DeviceFleet.Fleet;

namespace DeviceFleet.Service;

/// <summary>The <c>Fleet</c> section of the configuration.</summary>
[SuppressMessage("ReSharper", "AutoPropertyCanBeMadeGetOnly.Global", Justification = "The configuration sets it.")]
[SuppressMessage("ReSharper", "MemberCanBePrivate.Global", Justification = "The configuration sets it.")]
[SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Global", Justification = "The configuration sets it.")]
public sealed class FleetOptions {
  public const string SECTION = "Fleet";

  private const string OUT_OF_RANGE = $"{SECTION}:{{0}} must be from {{1}} to {{2}}.";

  [Range(1, 60_000, ErrorMessage = OUT_OF_RANGE)]
  public int TickMilliseconds { get; set; } = 100;

  [Range(1, 86_400, ErrorMessage = OUT_OF_RANGE)]
  public int OfflineAfterSeconds { get; set; } = 30;

  [Range(1, 10_000_000, ErrorMessage = OUT_OF_RANGE)]
  public int MaximumDevices { get; set; } = 1_000_000;

  [Range(1, 65_536, ErrorMessage = OUT_OF_RANGE)]
  public int PendingBatches { get; set; } = 256;

  [Range(0, 256, ErrorMessage = OUT_OF_RANGE)]
  public int Workers { get; set; }

  /// <summary>Relative to the content root. Empty turns snapshots off.</summary>
  public string SnapshotPath { get; set; } = "data/fleet.snapshot";

  [Range(1, 86_400, ErrorMessage = OUT_OF_RANGE)]
  public int SnapshotSeconds { get; set; } = 60;

  public FleetLimits ToLimits()
    => new(MaximumDevices, OfflineAfterSeconds * 1000L);
}
