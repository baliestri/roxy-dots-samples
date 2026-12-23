// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace CrowdSample.Drawing;

/// <summary>The two ways of drawing the crowd that this sample compares.</summary>
public enum DrawingMode {
  /// <summary>One instanced model filled by <c>CrowdRenderer</c>.</summary>
  Crowd,

  /// <summary>One Stride entity with a model per walker.</summary>
  StrideEntities
}
