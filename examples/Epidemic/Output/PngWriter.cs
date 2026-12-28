// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers.Binary;
using System.IO.Compression;

namespace Epidemic.Output;

/// <summary>Writes PNG files with 8 bits for each of red, green, and blue.</summary>
public static class PngWriter {
  private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

  /// <param name="output">Receives the file.</param>
  /// <param name="width">The pixels of a row.</param>
  /// <param name="height">The number of rows.</param>
  /// <param name="pixels">Three bytes per pixel, by rows.</param>
  public static void Write(Stream output, int width, int height, ReadOnlySpan<byte> pixels) {
    ArgumentOutOfRangeException.ThrowIfNotEqual(pixels.Length, width * height * 3, nameof(pixels));
    output.Write(Signature);

    Span<byte> header = stackalloc byte[13];
    BinaryPrimitives.WriteInt32BigEndian(header, width);
    BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
    header[8] = 8; // Bits per channel.
    header[9] = 2; // Red, green, and blue.
    header[10..].Clear(); // The only compression and filter methods, and no interlacing.
    WriteChunk(output, "IHDR"u8, header);

    using var data = new MemoryStream();
    using (var compressor = new ZLibStream(data, CompressionLevel.Optimal, true)) {
      var stride = width * 3;
      for (var row = 0; row < height; row++) {
        compressor.WriteByte(0); // This row has no filter.
        compressor.Write(pixels.Slice(row * stride, stride));
      }
    }

    WriteChunk(output, "IDAT"u8, data.GetBuffer().AsSpan(0, (int)data.Length));
    WriteChunk(output, "IEND"u8, []);
  }

  private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data) {
    Span<byte> number = stackalloc byte[4];
    BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
    output.Write(number);
    output.Write(type);
    output.Write(data);
    BinaryPrimitives.WriteUInt32BigEndian(number, ~UpdateCrc(UpdateCrc(uint.MaxValue, type), data));
    output.Write(number);
  }

  private static uint UpdateCrc(uint crc, ReadOnlySpan<byte> data) {
    foreach (var value in data) {
      crc ^= value;
      for (var bit = 0; bit < 8; bit++) crc = (crc & 1) == 0 ? crc >> 1 : crc >> 1 ^ 0xEDB88320;
    }

    return crc;
  }
}
