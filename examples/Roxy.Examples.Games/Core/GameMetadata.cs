// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Roxy.Examples.Games.Core;

public sealed class GameMetadata {
  public required string Id { get; init; }

  public required string Title { get; init; }

  public required string Genre { get; init; }

  public required string Summary { get; init; }

  public required string ControlsHint { get; init; }

  public required IReadOnlyList<string> FeatureBadges { get; init; }

  public required IReadOnlyList<GameActionDescriptor> Actions { get; init; }
}
