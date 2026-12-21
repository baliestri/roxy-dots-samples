// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Roxy.Entities.Serialization;
using static Roxy.Examples.Games.Games.SignalRelay.RelayComponents;

namespace Roxy.Examples.Games.Games.SignalRelay;

internal sealed class RelayRemapper : IEntityRemapper {
  public void RemapComponent(string displayName, Span<byte> rawData, int count, int stride, ulong sourceWorldId,
    ulong targetWorldId) {
    if (Unsafe.SizeOf<RawEntity>() != Unsafe.SizeOf<Entity>()) {
      throw new InvalidOperationException("Unexpected Entity size.");
    }

    if (string.Equals(displayName, nameof(RelayLink), StringComparison.Ordinal)) {
      var items = MemoryMarshal.Cast<byte, RelayLink>(rawData);
      for (var i = 0; i < count && i < items.Length; i++)
        items[i].Target = RemapHandle(items[i].Target, sourceWorldId, targetWorldId);

      return;
    }

    if (string.Equals(displayName, nameof(PortalExit), StringComparison.Ordinal)) {
      var items = MemoryMarshal.Cast<byte, PortalExit>(rawData);
      for (var i = 0; i < count && i < items.Length; i++)
        items[i].LinkedPortal = RemapHandle(items[i].LinkedPortal, sourceWorldId, targetWorldId);
    }

    _ = stride;
  }

  public void RemapResource(string displayName, Span<byte> rawData, ulong sourceWorldId, ulong targetWorldId) {
    if (!string.Equals(displayName, "relay-state", StringComparison.Ordinal)) {
      return;
    }

    ref var state = ref MemoryMarshal.AsRef<RelayBoardState>(rawData);
    state.HighlightedSource = RemapHandle(state.HighlightedSource, sourceWorldId, targetWorldId);
    state.LastSourceWorldId = sourceWorldId;
    state.LastTargetWorldId = targetWorldId;
  }

  private static Entity RemapHandle(Entity handle, ulong sourceWorldId, ulong targetWorldId) {
    if (handle == default ||
        handle.WorldId != sourceWorldId) {
      return handle;
    }

    var raw = Unsafe.BitCast<Entity, RawEntity>(handle);
    raw.WorldId = targetWorldId;
    return Unsafe.BitCast<RawEntity, Entity>(raw);
  }

  [StructLayout(LayoutKind.Sequential)]
  private struct RawEntity {
    public ulong WorldId;
    public uint Index;
    public uint Generation;
  }
}
