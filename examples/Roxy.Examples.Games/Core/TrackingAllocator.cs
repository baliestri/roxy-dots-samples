// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Numerics;
using System.Runtime.InteropServices;
using Roxy.Entities.Memory;

namespace Roxy.Examples.Games.Core;

public sealed class TrackingAllocator : INativeAllocator {
  private readonly Lock _gate = new();
  private readonly Dictionary<nint, nuint> _sizes = [];

  private ulong _allocatedBytes;
  private long _allocationCount;
  private ulong _peakBytes;

  public ulong AllocatedBytes {
    get
    {
      lock (_gate) {
        return _allocatedBytes;
      }
    }
  }

  public ulong PeakBytes {
    get
    {
      lock (_gate) {
        return _peakBytes;
      }
    }
  }

  public long AllocationCount {
    get
    {
      lock (_gate) {
        return _allocationCount;
      }
    }
  }

  public int ActiveAllocations {
    get
    {
      lock (_gate) {
        return _sizes.Count;
      }
    }
  }

  public unsafe nint Allocate(nuint bytes, nuint alignment) {
    if (!BitOperations.IsPow2(alignment)) {
      throw new ArgumentOutOfRangeException(nameof(alignment), alignment, "Alignment must be a nonzero power of two.");
    }

    if (bytes == 0) {
      return 0;
    }

    var effectiveAlignment = Math.Max(alignment, (nuint)nint.Size);
    var pointer = (nint)NativeMemory.AlignedAlloc(bytes, effectiveAlignment);
    if (pointer == 0) {
      throw new InvalidOperationException("Native allocation failed.");
    }

    lock (_gate) {
      _sizes.Add(pointer, bytes);
      _allocatedBytes += bytes;
      if (_allocatedBytes > _peakBytes) {
        _peakBytes = _allocatedBytes;
      }

      _allocationCount++;
    }

    return pointer;
  }

  public unsafe void Free(nint address) {
    if (address == 0) {
      return;
    }

    lock (_gate) {
      if (_sizes.Remove(address, out var bytes)) {
        _allocatedBytes -= bytes;
      }
    }

    NativeMemory.AlignedFree((void*)address);
  }
}
