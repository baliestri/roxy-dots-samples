// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using Frontier.Simulation.Components;

namespace Frontier.Simulation.Economy;

[StructLayout(LayoutKind.Auto)]
public readonly record struct ResourceBundle(
  int Wood = 0,
  int Stone = 0,
  int Food = 0,
  int Planks = 0,
  int CutStone = 0,
  int Rations = 0) {
  public int TotalUnits => Wood + Stone + Food + Planks + CutStone + Rations;

  public bool CanAfford(in ColonyStockpile s)
    => s.Wood >= Wood &&
       s.Stone >= Stone &&
       s.Food >= Food &&
       s.Planks >= Planks &&
       s.CutStone >= CutStone &&
       s.Rations >= Rations;

  public void DeductFrom(ref ColonyStockpile s) {
    s.Wood -= Wood;
    s.Stone -= Stone;
    s.Food -= Food;
    s.Planks -= Planks;
    s.CutStone -= CutStone;
    s.Rations -= Rations;
  }

  public void CreditHalfRefund(ref ColonyStockpile s) {
    var cap = Math.Max(1, s.StorageCap);
    s.Wood = Math.Min(cap, s.Wood + Wood / 2);
    s.Stone = Math.Min(cap, s.Stone + Stone / 2);
    s.Food = Math.Min(cap, s.Food + Food / 2);
    s.Planks = Math.Min(cap, s.Planks + Planks / 2);
    s.CutStone = Math.Min(cap, s.CutStone + CutStone / 2);
    s.Rations = Math.Min(cap, s.Rations + Rations / 2);
  }
}
