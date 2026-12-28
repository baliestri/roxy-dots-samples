// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Epidemic.Simulation;

/// <summary>How many agents were in each state at the end of a day. Day 0 is the start.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct DayTotals(int Day, int Susceptible, int Infectious, int Recovered);
