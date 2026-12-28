// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Epidemic.Simulation;

/// <summary>How agents move, and so whom they meet.</summary>
public enum Mixing {
  /// <summary>To the same cell or one beside it. The infection crosses the map as a wave.</summary>
  Local,

  /// <summary>To any cell of the map. This is what the SIR model assumes.</summary>
  Uniform
}
