// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace CrowdSample.Measurement;

/// <summary>What one combination of mode and count measured, in milliseconds.</summary>
public sealed record BenchmarkResult(string Mode, int Count, double FrameMedian, double Frame95, double WorkMedian);
