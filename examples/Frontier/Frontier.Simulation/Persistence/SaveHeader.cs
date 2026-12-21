// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Simulation.Persistence;

[StructLayout(LayoutKind.Auto)]
public readonly record struct SaveHeader(
  uint FormatVersion,
  uint Seed,
  int DayCount,
  float TimeOfDay,
  int ColonistCount,
  int BuildingCount,
  int SnapshotByteLength);
