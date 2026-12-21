// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Simulation.Economy;

[StructLayout(LayoutKind.Auto)]
public readonly record struct PlacementResult(
  bool Valid,
  string Reason,
  float WorldX,
  float WorldY,
  float WorldZ);
