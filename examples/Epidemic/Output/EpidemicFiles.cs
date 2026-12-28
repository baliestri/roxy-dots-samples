// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Globalization;
using Epidemic.Simulation;

namespace Epidemic.Output;

/// <summary>Writes the curve and the maps of an epidemic to a directory.</summary>
public sealed class EpidemicFiles : IDisposable {
  private readonly StreamWriter _curve;
  private readonly string _directory;
  private readonly MapImage _image;

  /// <summary>Creates the directory when it is missing, and starts <c>epidemic.csv</c>.</summary>
  public EpidemicFiles(string directory, int side) {
    _directory = directory;
    _image = new MapImage(side);
    Directory.CreateDirectory(directory);
    _curve = new StreamWriter(Path.Combine(directory, "epidemic.csv")) { NewLine = "\n" };
    _curve.WriteLine("day,susceptible,infectious,recovered");
  }

  public void Dispose()
    => _curve.Dispose();

  public void WriteTotals(DayTotals totals)
    => _curve.WriteLine(string.Create(CultureInfo.InvariantCulture,
      $"{totals.Day},{totals.Susceptible},{totals.Infectious},{totals.Recovered}"));

  public void WriteMap(int day, ReadOnlySpan<CellTotals> cells) {
    _image.Draw(cells);
    var name = string.Create(CultureInfo.InvariantCulture, $"day-{day:D4}.png");
    using var file = File.Create(Path.Combine(_directory, name));
    PngWriter.Write(file, _image.Size, _image.Size, _image.Pixels);
  }
}
