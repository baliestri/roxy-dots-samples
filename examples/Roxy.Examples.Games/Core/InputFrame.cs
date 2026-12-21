// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Roxy.Examples.Games.Core;

[StructLayout(LayoutKind.Sequential)]
public struct InputFrame {
  public float MoveX;
  public float MoveY;
  public bool ActionPrimary;
  public bool ActionSecondary;
  public float PointerX;
  public float PointerY;
  public bool PointerDown;
  public bool PointerJustPressed;
  public bool PointerJustReleased;
  public int ToolIndex;
}
