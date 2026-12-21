// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Frontier.Simulation.Components;

namespace Frontier.Simulation.Economy;

public static class BuildingCatalog {
  public const int BASE_STORAGE_CAP = 100;
  public const int BASE_POPULATION_CAP = 12;
  public const byte MAX_LEVEL = 3;

  private readonly static BuildingKind[] _allKinds = [
    BuildingKind.House,
    BuildingKind.LumberMill,
    BuildingKind.Masonry,
    BuildingKind.Bakery,
    BuildingKind.Warehouse,
    BuildingKind.Market
  ];

  private readonly static BuildingDefinition[] _definitions = [
    CreateHouse(),
    CreateLumberMill(),
    CreateMasonry(),
    CreateBakery(),
    CreateWarehouse(),
    CreateMarket()
  ];

  public static IReadOnlyList<BuildingKind> AllKinds => _allKinds;

  public static IReadOnlyList<BuildingDefinition> AllDefinitions => _definitions;

  public static bool TryParseKind(int raw, out BuildingKind kind) {
    if (raw is >= (int)BuildingKind.House and <= (int)BuildingKind.Market) {
      kind = (BuildingKind)raw;
      return true;
    }

    kind = default;
    return false;
  }

  public static BuildingDefinition GetDefinition(BuildingKind kind)
    => kind switch {
      BuildingKind.House => _definitions[0],
      BuildingKind.LumberMill => _definitions[1],
      BuildingKind.Masonry => _definitions[2],
      BuildingKind.Bakery => _definitions[3],
      BuildingKind.Warehouse => _definitions[4],
      BuildingKind.Market => _definitions[5],
      var _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown building kind.")
    };

  public static BuildingTierSpec GetTier(BuildingKind kind, byte level) {
    var def = GetDefinition(kind);
    var idx = Math.Clamp((int)level, 1, MAX_LEVEL) - 1;
    return def.Tiers[idx];
  }

  public static ResourceBundle GetCumulativeCost(BuildingKind kind, byte completedLevel) {
    var max = Math.Clamp((int)completedLevel, 1, MAX_LEVEL);
    var def = GetDefinition(kind);
    var wood = 0;
    var stone = 0;
    var food = 0;
    var planks = 0;
    var cutStone = 0;
    var rations = 0;

    for (var i = 0; i < max; i++) {
      var c = def.Tiers[i].Cost;
      wood += c.Wood;
      stone += c.Stone;
      food += c.Food;
      planks += c.Planks;
      cutStone += c.CutStone;
      rations += c.Rations;
    }

    return new ResourceBundle(wood, stone, food, planks, cutStone, rations);
  }

  private static BuildingDefinition CreateHouse()
    => new(
      BuildingKind.House,
      "House",
      "Raises population cap and recruits new colonists.",
      1,
      [
        new BuildingTierSpec(1, new ResourceBundle(12, 6), 6f, 30f, ResourceKind.None, 0,
          ResourceKind.None, 0, 4, 0, 0),
        new BuildingTierSpec(2, new ResourceBundle(Planks: 10, CutStone: 8), 8f, 26f, ResourceKind.None, 0,
          ResourceKind.None, 0, 8, 0, 0),
        new BuildingTierSpec(3, new ResourceBundle(Planks: 18, CutStone: 16, Rations: 6), 11f, 22f,
          ResourceKind.None, 0, ResourceKind.None, 0, 14, 0, 0)
      ]);

  private static BuildingDefinition CreateLumberMill()
    => new(
      BuildingKind.LumberMill,
      "Lumber Mill",
      "Refines raw Wood into Planks for advanced buildings.",
      1,
      [
        new BuildingTierSpec(1, new ResourceBundle(14, 8), 7f, 8f, ResourceKind.Wood, 2,
          ResourceKind.Planks, 2, 0, 0, 0),
        new BuildingTierSpec(2, new ResourceBundle(Stone: 10, Planks: 12), 9f, 7f, ResourceKind.Wood, 3,
          ResourceKind.Planks, 4, 0, 0, 0),
        new BuildingTierSpec(3, new ResourceBundle(Planks: 20, CutStone: 14), 12f, 6f, ResourceKind.Wood, 4,
          ResourceKind.Planks, 6, 0, 0, 0)
      ]);

  private static BuildingDefinition CreateMasonry()
    => new(
      BuildingKind.Masonry,
      "Masonry",
      "Shapes raw Stone into Cut Stone blocks.",
      1,
      [
        new BuildingTierSpec(1, new ResourceBundle(10, 14), 7f, 9f, ResourceKind.Stone, 2,
          ResourceKind.CutStone, 2, 0, 0, 0),
        new BuildingTierSpec(2, new ResourceBundle(Stone: 12, Planks: 10), 9f, 8f, ResourceKind.Stone, 3,
          ResourceKind.CutStone, 4, 0, 0, 0),
        new BuildingTierSpec(3, new ResourceBundle(Planks: 16, CutStone: 20), 12f, 6.5f, ResourceKind.Stone, 4,
          ResourceKind.CutStone, 6, 0, 0, 0)
      ]);

  private static BuildingDefinition CreateBakery()
    => new(
      BuildingKind.Bakery,
      "Bakery",
      "Cooks harvested Food into durable Rations.",
      1,
      [
        new BuildingTierSpec(1, new ResourceBundle(12, 10), 6.5f, 8f, ResourceKind.Food, 2,
          ResourceKind.Rations, 3, 0, 0, 0),
        new BuildingTierSpec(2, new ResourceBundle(Planks: 12, CutStone: 8), 8.5f, 7f, ResourceKind.Food, 3,
          ResourceKind.Rations, 5, 0, 0, 0),
        new BuildingTierSpec(3, new ResourceBundle(Planks: 18, CutStone: 14), 11f, 6f, ResourceKind.Food, 4,
          ResourceKind.Rations, 8, 0, 0, 0)
      ]);

  private static BuildingDefinition CreateWarehouse()
    => new(
      BuildingKind.Warehouse,
      "Warehouse",
      "Expands stockpile storage and serves as a gatherer drop-off.",
      1,
      [
        new BuildingTierSpec(1, new ResourceBundle(16, 12), 8f, 0f, ResourceKind.None, 0,
          ResourceKind.None, 0, 0, 80, 0),
        new BuildingTierSpec(2, new ResourceBundle(Planks: 14, CutStone: 14), 10f, 0f, ResourceKind.None, 0,
          ResourceKind.None, 0, 0, 160, 0),
        new BuildingTierSpec(3, new ResourceBundle(Planks: 24, CutStone: 24), 13f, 0f, ResourceKind.None, 0,
          ResourceKind.None, 0, 0, 280, 0)
      ]);

  private static BuildingDefinition CreateMarket()
    => new(
      BuildingKind.Market,
      "Market",
      "Boosts workshop speed and balances surplus colony supplies.",
      1,
      [
        new BuildingTierSpec(1, new ResourceBundle(18, 14, Planks: 5), 9f, 10f, ResourceKind.None, 0,
          ResourceKind.None, 1, 0, 0, 1500),
        new BuildingTierSpec(2, new ResourceBundle(Planks: 18, CutStone: 16, Rations: 6), 11f, 7f, ResourceKind.None, 0,
          ResourceKind.None, 1, 0, 0, 3000),
        new BuildingTierSpec(3, new ResourceBundle(Planks: 28, CutStone: 26, Rations: 12), 14f, 5f,
          ResourceKind.None, 0, ResourceKind.None, 1, 0, 0, 5000)
      ]);
}
