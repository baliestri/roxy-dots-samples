// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Epidemic.Simulation;

/// <summary>The three ways of storing and visiting the agents that this sample compares.</summary>
public enum SimulationMode {
  /// <summary>Components in a World, updated on one thread.</summary>
  Systems,

  /// <summary>The same World, with a worker pool.</summary>
  Parallel,

  /// <summary>One object per agent, updated in a loop on one thread.</summary>
  Objects
}
