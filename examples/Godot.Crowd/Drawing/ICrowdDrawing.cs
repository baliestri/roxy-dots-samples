// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace CrowdSample.Drawing;

/// <summary>Shows the current transforms of a simulation.</summary>
public interface ICrowdDrawing : IDisposable {
  /// <summary>How many entities the last <see cref="Sync" /> showed.</summary>
  int VisibleCount { get; }

  /// <summary>Copies the transforms from the World to the engine.</summary>
  void Sync();
}
