// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Drawing;

namespace CrowdSample.Simulation;

/// <summary>Moves a crowd, and hands every walker to the drawing.</summary>
public interface ICrowdSimulation : IDisposable {
  void Step(float seconds);

  void Draw(ICrowdCanvas canvas);
}
