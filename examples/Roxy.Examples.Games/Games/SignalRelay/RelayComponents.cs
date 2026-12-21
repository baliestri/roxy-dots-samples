// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Roxy.Examples.Games.Games.SignalRelay;

internal static class RelayComponents {
  internal const int NODE_KIND_EMITTER = 0;
  internal const int NODE_KIND_RELAY = 1;
  internal const int NODE_KIND_RECEPTOR = 2;
  internal const int NODE_KIND_PORTAL = 3;

  [Tag]
  internal readonly struct RelayNodeTag : IComponent;

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct RelayNode(float x, float y, int kind, int poweredTicks) : IComponent {
    public float X = x;
    public float Y = y;
    public int Kind = kind;
    public int PoweredTicks = poweredTicks;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct RelayLink(Entity target) : IComponent {
    public Entity Target = target;
  }

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct PortalExit(Entity linkedPortal) : IComponent {
    public Entity LinkedPortal = linkedPortal;
  }

  [StructLayout(LayoutKind.Sequential)]
  internal struct RelayBoardState {
    public int Level;
    public int ReceptorsTotal;
    public int ReceptorsPowered;
    public int CloneCount;
    public Entity HighlightedSource;
    public ulong LastSourceWorldId;
    public ulong LastTargetWorldId;
  }
}
