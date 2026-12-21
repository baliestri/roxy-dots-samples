// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Roxy.Examples.Games.Core;

public sealed class GameMetrics {
  public int EntityCount { get; init; }

  public int ArchetypeCount { get; init; }

  public int ChunkCount { get; init; }

  public ulong NativeAllocatedBytes { get; init; }

  public int CommandsPending { get; init; }

  public long TotalCommandsApplied { get; init; }

  public int LastSnapshotBytes { get; init; }

  public int Workers { get; init; }

  public bool MultithreadingSupported { get; init; }

  public double StepDurationMs { get; init; }

  public int Score { get; init; }

  public string Status { get; init; } = "Playing";

  public string Detail { get; init; } = string.Empty;
}
