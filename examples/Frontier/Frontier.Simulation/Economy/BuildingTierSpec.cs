// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using Frontier.Simulation.Components;

namespace Frontier.Simulation.Economy;

[StructLayout(LayoutKind.Auto)]
public readonly record struct BuildingTierSpec(
  byte Level,
  ResourceBundle Cost,
  float WorkSeconds,
  float CycleSeconds,
  ResourceKind InputKind,
  int InputAmount,
  ResourceKind OutputKind,
  int OutputAmount,
  int PopulationBonus,
  int StorageBonus,
  int MarketBonusBps);
