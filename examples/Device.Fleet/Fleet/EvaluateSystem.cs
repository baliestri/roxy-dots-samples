// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using Roxy.Entities;

namespace DeviceFleet.Fleet;

/// <summary>Raises and clears the alerts of the online devices.</summary>
[System]
[Parallel]
[WithAll<Online>]
[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
public readonly partial struct EvaluateSystem : ISystem {
  public void Execute(Entity entity, in Reading reading, in Alert alert, [Resource] in FleetClock clock,
    CommandBuffer commands) {
    var active = FleetRules.Evaluate(alert.Active, reading.Temperature, reading.Battery);
    if (active != alert.Active) {
      commands.Set(entity, new Alert { Active = active, ChangedAt = clock.Now, ChangedTick = clock.Tick });
    }
  }
}
