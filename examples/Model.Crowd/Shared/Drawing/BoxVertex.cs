// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CrowdSample.Drawing;

/// <summary>A corner of one face of the box.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly struct BoxVertex(Vector3 position, Vector3 normal) {
  public readonly static VertexDeclaration Declaration = new(
    new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
    new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0));

  public readonly Vector3 Position = position;
  public readonly Vector3 Normal = normal;
}
