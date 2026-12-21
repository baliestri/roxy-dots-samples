// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Simulation.Generation;

[StructLayout(LayoutKind.Sequential)]
public struct TerrainCell : IEquatable<TerrainCell> {
  public float Height;
  public float Moisture;
  public float Slope;
  public BiomeKind Biome;
  public byte Walkable;

  public readonly bool Equals(TerrainCell other)
    => Height.Equals(other.Height) &&
       Moisture.Equals(other.Moisture) &&
       Slope.Equals(other.Slope) &&
       Biome == other.Biome &&
       Walkable == other.Walkable;

  public override readonly bool Equals(object? obj)
    => obj is TerrainCell other && Equals(other);

  public override readonly int GetHashCode()
    => HashCode.Combine(Height, Moisture, Slope, Biome, Walkable);

  public static bool operator ==(TerrainCell left, TerrainCell right)
    => left.Equals(right);

  public static bool operator !=(TerrainCell left, TerrainCell right)
    => !left.Equals(right);
}
