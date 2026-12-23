// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Simulation;
using Microsoft.Xna.Framework;

namespace CrowdSample.Drawing;

/// <summary>Draws the poses of one frame.</summary>
public interface ICrowdDrawing : IDisposable {
  /// <summary>Draws the first <paramref name="count" /> poses.</summary>
  void Draw(Pose[] poses, int count, in Matrix view, in Matrix projection);
}
