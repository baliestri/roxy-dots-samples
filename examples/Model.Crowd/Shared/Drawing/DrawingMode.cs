// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace CrowdSample.Drawing;

/// <summary>The two ways of drawing the crowd that this sample compares.</summary>
public enum DrawingMode {
  /// <summary>One draw call for the whole crowd.</summary>
  Instanced,

  /// <summary>One draw call per walker.</summary>
  DrawCalls
}
