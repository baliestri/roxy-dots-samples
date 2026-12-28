// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace DeviceFleet.Tests;

/// <summary>A directory of one test, deleted at its end.</summary>
public sealed class TemporaryDirectory : IDisposable {
  private readonly string _path = Directory.CreateTempSubdirectory("device-fleet-").FullName;

  /// <summary>A path that does not exist yet, in a directory that does not exist either.</summary>
  public string SnapshotPath => Path.Combine(_path, "data", "fleet.snapshot");

  public void Dispose()
    => Directory.Delete(_path, true);
}
