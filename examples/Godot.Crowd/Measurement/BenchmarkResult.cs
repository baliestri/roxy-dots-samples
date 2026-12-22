// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Drawing;

namespace CrowdSample.Measurement;

/// <summary>What one combination measured, in milliseconds.</summary>
public sealed record BenchmarkResult(
  DrawingMode Mode,
  int Count,
  double FrameMedian,
  double Frame95,
  double CopyMedian);
