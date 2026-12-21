// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Frontier.Simulation.Components;

namespace Frontier.Simulation.Economy;

public sealed record BuildingDefinition(
  BuildingKind Kind,
  string DisplayName,
  string Summary,
  byte HalfExtentCells,
  IReadOnlyList<BuildingTierSpec> Tiers);
