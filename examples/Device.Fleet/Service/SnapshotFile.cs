// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace DeviceFleet.Service;

/// <summary>The file of the last snapshot. It always holds a whole one.</summary>
/// <param name="path">Where it is, or null to keep no snapshots.</param>
public sealed class SnapshotFile(string? path) {
  public bool IsEnabled => path is not null;

  public string Path => path ?? throw new InvalidOperationException("Snapshots are off.");

  /// <summary>Returns null when there is no file.</summary>
  public byte[]? Read()
    => File.Exists(path) ? File.ReadAllBytes(path) : null;

  /// <summary>Writes another file and then replaces the previous one, which stays as it was if this fails.</summary>
  public void Write(ReadOnlySpan<byte> snapshot) {
    var temporary = $"{Path}.tmp";
    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
    using (var stream = File.Create(temporary)) {
      stream.Write(snapshot);
      stream.Flush(true);
    }

    File.Move(temporary, Path, true);
  }
}
