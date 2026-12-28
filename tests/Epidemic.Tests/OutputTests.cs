// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Epidemic.Output;
using Epidemic.Simulation;

namespace Epidemic.Tests;

public sealed class OutputTests : IDisposable {
  private readonly string _directory = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

  public void Dispose() {
    if (Directory.Exists(_directory)) {
      Directory.Delete(_directory, true);
    }
  }

  [Fact]
  public void A_png_keeps_its_pixels() {
    var pixels = new byte[7 * 5 * 3];
    new Random(1).NextBytes(pixels);
    using var file = new MemoryStream();
    PngWriter.Write(file, 7, 5, pixels);

    var (width, height, decoded) = Decode(file.ToArray());
    Assert.Equal((7, 5), (width, height));
    Assert.Equal(pixels, decoded);
  }

  [Fact]
  public void A_cell_becomes_a_block_with_the_color_of_its_agents() {
    var image = new MapImage(300);
    var cells = new CellTotals[300 * 300];
    cells[0] = new CellTotals(4, 0, 0);
    cells[1] = new CellTotals(1, 1, 0);
    cells[300] = new CellTotals(0, 0, 9);
    image.Draw(cells);

    // Three pixels per cell, the most that fit in 1,000.
    Assert.Equal(900, image.Size);
    Assert.Equal((0, 90, 181), PixelAt(2, 2));
    Assert.Equal((115, 105, 90), PixelAt(3, 0));
    Assert.Equal((200, 200, 200), PixelAt(0, 3));
    Assert.Equal((0, 0, 0), PixelAt(6, 0));
    Assert.Equal(2_000, new MapImage(2_000).Size);
    return;

    (int Red, int Green, int Blue) PixelAt(int x, int y) {
      var pixel = image.Pixels.Slice((y * image.Size + x) * 3, 3);
      return (pixel[0], pixel[1], pixel[2]);
    }
  }

  [Fact]
  public void A_run_writes_the_curve_and_the_maps() {
    var report = Run($"--output={_directory}", "--days=25", "--images=10");

    var curve = File.ReadAllLines(Path.Combine(_directory, "epidemic.csv"));
    Assert.Equal("day,susceptible,infectious,recovered", curve[0]);
    Assert.Equal(Enumerable.Range(0, 26), curve.Skip(1).Select(line => int.Parse(line.Split(',')[0], null)));
    Assert.Equal("day-0000.png day-0010.png day-0020.png day-0025.png",
      string.Join(' ', Directory.GetFiles(_directory, "*.png").Select(Path.GetFileName).Order(StringComparer.Ordinal)));
    var (width, height, _) = Decode(File.ReadAllBytes(Path.Combine(_directory, "day-0025.png")));
    Assert.Equal((1_000, 1_000), (width, height));
    Assert.Contains("in 25 days", report, StringComparison.Ordinal);
    Assert.Contains(Path.GetFullPath(_directory), report, StringComparison.Ordinal);
  }

  [Fact]
  public void A_run_ends_when_nobody_is_infectious() {
    var report = Run("--beta=0", "--gamma=10");
    Assert.Contains("with 0 still infectious", report, StringComparison.Ordinal);
    Assert.DoesNotContain("in 1000 days", report, StringComparison.Ordinal);
    Assert.DoesNotContain("Files:", report, StringComparison.Ordinal);
  }

  private static string Run(params string[] arguments) {
    Assert.True(EpidemicOptions.TryParse(["--agents=10000", .. arguments], out var options, out var error), error);
    using var report = new StringWriter();
    EpidemicRun.Execute(options, report);
    return report.ToString();
  }

  /// <summary>Reads the files that <see cref="PngWriter" /> writes, and checks every checksum.</summary>
  private static (int Width, int Height, byte[] Pixels) Decode(ReadOnlySpan<byte> file) {
    Assert.Equal([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], file[..8].ToArray());
    file = file[8..];
    var chunks = new Dictionary<string, byte[]>(StringComparer.Ordinal);
    while (!file.IsEmpty) {
      var length = BinaryPrimitives.ReadInt32BigEndian(file);
      Assert.Equal(BinaryPrimitives.ReadUInt32BigEndian(file[(8 + length)..]), Crc(file.Slice(4, 4 + length)));
      chunks.Add(Encoding.ASCII.GetString(file.Slice(4, 4)), file.Slice(8, length).ToArray());
      file = file[(12 + length)..];
    }

    Assert.Equal("IHDR IDAT IEND", string.Join(' ', chunks.Keys));
    var header = chunks["IHDR"];
    Assert.Equal([8, 2, 0, 0, 0], header[8..]);
    var width = BinaryPrimitives.ReadInt32BigEndian(header);
    var height = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(4));

    using var data = new ZLibStream(new MemoryStream(chunks["IDAT"]), CompressionMode.Decompress);
    var pixels = new byte[width * height * 3];
    for (var row = 0; row < height; row++) {
      Assert.Equal(0, data.ReadByte());
      data.ReadExactly(pixels, row * width * 3, width * 3);
    }

    Assert.Equal(-1, data.ReadByte());
    return (width, height, pixels);
  }

  /// <summary>The checksum of the PNG specification, written apart from the one it checks.</summary>
  private static uint Crc(ReadOnlySpan<byte> data) {
    ulong remainder = 0xFFFFFFFF;
    foreach (var value in data) {
      remainder ^= value;
      for (var bit = 0; bit < 8; bit++) remainder = remainder % 2 == 0 ? remainder / 2 : remainder / 2 ^ 0xEDB88320;
    }

    return (uint)(remainder ^ 0xFFFFFFFF);
  }
}
