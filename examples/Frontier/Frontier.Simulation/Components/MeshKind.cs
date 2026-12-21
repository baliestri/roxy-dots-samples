// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;

namespace Frontier.Simulation.Components;

[SuppressMessage("ReSharper", "UnusedMember.Global",
  Justification = "Numeric mesh IDs mirror Frontier.Web ProceduralAssetCatalog entries resolved by offset.")]
public enum MeshKind : uint {
  Tree = 1,
  Rock = 2,
  Bush = 3,
  Camp = 4,
  Colonist = 5,
  Grass = 6,
  Scaffold = 7,
  HouseLv1 = 8,
  HouseLv2 = 9,
  HouseLv3 = 10,
  LumberMillLv1 = 11,
  LumberMillLv2 = 12,
  LumberMillLv3 = 13,
  MasonryLv1 = 14,
  MasonryLv2 = 15,
  MasonryLv3 = 16,
  BakeryLv1 = 17,
  BakeryLv2 = 18,
  BakeryLv3 = 19,
  WarehouseLv1 = 20,
  WarehouseLv2 = 21,
  WarehouseLv3 = 22,
  MarketLv1 = 23,
  MarketLv2 = 24,
  MarketLv3 = 25
}
