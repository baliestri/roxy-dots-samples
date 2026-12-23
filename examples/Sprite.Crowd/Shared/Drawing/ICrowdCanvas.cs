// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace CrowdSample.Drawing;

/// <summary>Receives the walkers of one frame.</summary>
public interface ICrowdCanvas {
  void Draw(float x, float y);
}
