// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Simulation.Generation;

[StructLayout(LayoutKind.Sequential)]
public struct IslandMetadata {
  public uint Seed;
  public int Width;
  public int Height;
  public float CellSize;
  public float WaterLevel;
  public uint TerrainRevision;
}
