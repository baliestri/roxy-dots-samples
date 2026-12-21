// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Simulation.Components;

[StructLayout(LayoutKind.Sequential)]
[Component]
public struct BuildingState : IComponent {
  public BuildingKind Kind;
  public byte Level;
  public byte TargetLevel;
  public BuildingPhase Phase;
  public float WorkProgress;
  public float WorkRequired;
  public float ProductionTimer;
  public int GridX;
  public int GridZ;
  public byte HalfExtentCells;
}
