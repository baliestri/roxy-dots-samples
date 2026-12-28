// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Epidemic.Simulation;

/// <summary>The states of an agent, which only moves forward through them.</summary>
public enum HealthState : byte {
  Susceptible,
  Infectious,
  Recovered
}
