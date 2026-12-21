// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using Roxy.Entities.Collections;
using Roxy.Entities.Memory;

namespace Roxy.Examples.Games.Core;

public sealed class RenderBuffer(int initialCapacity) : IDisposable {
  public const float LOGICAL_WIDTH = 960f;
  public const float LOGICAL_HEIGHT = 540f;

  private NativeList<RenderCommand> _commands = new(initialCapacity, NativeAllocators.Persistent);

  public RenderBuffer() : this(1024) {
  }

  public int Count => _commands.IsCreated ? _commands.Length : 0;

  public void Dispose() {
    if (_commands.IsCreated) {
      _commands.Dispose();
    }
  }

  public void Clear() {
    if (_commands.IsCreated) {
      _commands.Clear();
    }
  }

  public void AddRect(float x, float y, float width, float height, float thickness, uint rgba)
    => _commands.Add(RenderCommand.Create(RenderPrimitiveKind.Rect, x, y, width, height, 0f, thickness, rgba));

  public void AddFilledRect(float x, float y, float width, float height, uint rgba)
    => _commands.Add(RenderCommand.Create(RenderPrimitiveKind.FilledRect, x, y, width, height, 0f, 0f, rgba));

  public void AddCircle(float cx, float cy, float radius, float thickness, uint rgba)
    => _commands.Add(RenderCommand.Create(RenderPrimitiveKind.Circle, cx, cy, radius, radius, 0f, thickness, rgba));

  public void AddFilledCircle(float cx, float cy, float radius, uint rgba)
    => _commands.Add(RenderCommand.Create(RenderPrimitiveKind.FilledCircle, cx, cy, radius, radius, 0f, 0f, rgba));

  public void AddLine(float x1, float y1, float x2, float y2, float thickness, uint rgba)
    => _commands.Add(RenderCommand.Create(RenderPrimitiveKind.Line, x1, y1, x2, y2, 0f, thickness, rgba));

  public void AddRing(float cx, float cy, float radius, float thickness, uint rgba, float progress = 1f)
    => _commands.Add(RenderCommand.Create(RenderPrimitiveKind.Ring, cx, cy, radius, progress, 0f, thickness, rgba));

  public void AddTriangle(float cx, float cy, float radius, float angle, float thickness, uint rgba, int filled = 0)
    => _commands.Add(RenderCommand.Create(RenderPrimitiveKind.Triangle, cx, cy, radius, radius, angle, thickness, rgba,
      filled));

  public ReadOnlySpan<byte> AsBytes()
    => _commands.IsCreated
      ? MemoryMarshal.AsBytes(_commands.AsReadOnlySpan())
      : ReadOnlySpan<byte>.Empty;
}
