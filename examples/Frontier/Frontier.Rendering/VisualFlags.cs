// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;

namespace Frontier.Rendering;

[Flags]
[SuppressMessage("ReSharper", "UnusedMember.Global",
  Justification = "Bitmask flags mirror WGSL shader constants consumed by Frontier.Web.")]
public enum VisualFlags : uint {
  None = 0u,
  Selected = 1u,
  WindSway = 2u,
  UnderConstruction = 4u,
  GhostValid = 8u,
  GhostInvalid = 16u
}
