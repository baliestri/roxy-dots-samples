// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Roxy.Entities;

namespace DeviceFleet.Fleet;

/// <summary>Makes silent devices offline.</summary>
[System]
[Parallel]
[WithAll<Online>]
[StructLayout(LayoutKind.Auto)]
[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
public readonly partial struct OfflineSystem(long openedAt, long offlineAfter) : ISystem {
  public void Execute(Entity entity, in Reading reading, in Alert alert, [Resource] in FleetClock clock,
    CommandBuffer commands) {
    if (!FleetRules.IsSilent(reading.ReceivedAt, openedAt, clock.Now, offlineAfter)) {
      return;
    }

    commands.SetEnabled<Online>(entity, false);
    commands.Set(entity,
      new Alert { Active = alert.Active | Alerts.Offline, ChangedAt = clock.Now, ChangedTick = clock.Tick });
  }
}
