// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace DeviceFleet.Fleet;

/// <summary>What happened to the readings.</summary>
/// <param name="Applied">The readings that reached a device.</param>
/// <param name="Ignored">The readings that did not.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ReadingCounts(long Applied, long Ignored);
