// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace CrowdSample.Simulation;

/// <summary>The three ways of moving the crowd that this sample compares.</summary>
public enum SimulationMode {
  /// <summary>Components in a World, moved by a Roxy DOTS system on one thread.</summary>
  Systems,

  /// <summary>The same, with the system marked as parallel.</summary>
  Parallel,

  /// <summary>One object per walker, moved in a loop on one thread.</summary>
  Objects
}
