// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Simulation.Components;

[StructLayout(LayoutKind.Sequential)]
public struct ColonyStockpile {
  public int Wood;
  public int Stone;
  public int Food;
  public int Planks;
  public int CutStone;
  public int Rations;
  public int StorageCap;
  public int PopulationCap;
  public int MarketBonusBps;
  public int ColonistCount;
  public Entity CampEntity;
  public float CampX;
  public float CampY;
  public float CampZ;
}
