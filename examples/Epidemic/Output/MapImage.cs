// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Epidemic.Simulation;

namespace Epidemic.Output;

/// <summary>Draws a map as RGB pixels, with one square block per cell.</summary>
public sealed class MapImage {
  private const int MAXIMUM_SIZE = 1_000;

  private readonly int _block;
  private readonly byte[] _pixels;
  private readonly int _side;

  public MapImage(int side) {
    _side = side;
    _block = Math.Max(1, MAXIMUM_SIZE / side);
    Size = side * _block;
    _pixels = new byte[Size * Size * 3];
  }

  /// <summary>The pixels on each edge.</summary>
  public int Size { get; }

  /// <summary>Three bytes per pixel, by rows. Each call to <see cref="Draw" /> replaces them.</summary>
  public ReadOnlySpan<byte> Pixels => _pixels;

  public void Draw(ReadOnlySpan<CellTotals> cells) {
    var stride = Size * 3;
    for (var row = 0; row < _side; row++) {
      var line = _pixels.AsSpan(row * _block * stride, stride);
      for (var column = 0; column < _side; column++) {
        var (red, green, blue) = ColorOf(cells[row * _side + column]);
        for (var x = column * _block; x < (column + 1) * _block; x++) {
          line[x * 3] = red;
          line[x * 3 + 1] = green;
          line[x * 3 + 2] = blue;
        }
      }

      for (var copy = 1; copy < _block; copy++) line.CopyTo(_pixels.AsSpan((row * _block + copy) * stride));
    }
  }

  /// <summary>
  ///   Mixes blue for susceptible, orange for infectious, and gray for recovered, which stay distinct for
  ///   color-blind readers. An empty cell is black.
  /// </summary>
  private static (byte Red, byte Green, byte Blue) ColorOf(CellTotals cell) {
    var count = cell.Susceptible + cell.Infectious + cell.Recovered;
    if (count == 0) {
      return (0, 0, 0);
    }

    return (Mix(0, 230, 200), Mix(90, 120, 200), Mix(181, 0, 200));

    byte Mix(int susceptible, int infectious, int recovered) {
      return (byte)((cell.Susceptible * susceptible + cell.Infectious * infectious + cell.Recovered * recovered) /
                    count);
    }
  }
}
