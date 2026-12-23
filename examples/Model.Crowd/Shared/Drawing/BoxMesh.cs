// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CrowdSample.Drawing;

/// <summary>A box about the size of a person, created in code.</summary>
public sealed class BoxMesh : IDisposable {
  private const int VERTEX_COUNT = 24;
  private const int TRIANGLE_COUNT = 12;

  private readonly static Vector3 _halfSize = new(0.3f, 0.8f, 0.3f);

  public BoxMesh(GraphicsDevice device) {
    var vertices = new List<BoxVertex>(VERTEX_COUNT);
    var indices = new List<short>(TRIANGLE_COUNT * 3);
    foreach (var normal in new[] {
               Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Backward, Vector3.Forward
             }) {
      var first = vertices.Count;
      var up = normal.Y == 0 ? Vector3.Up : Vector3.Right;
      var right = Vector3.Cross(up, normal);
      vertices.Add(new BoxVertex((normal - right - up) * _halfSize, normal));
      vertices.Add(new BoxVertex((normal - right + up) * _halfSize, normal));
      vertices.Add(new BoxVertex((normal + right + up) * _halfSize, normal));
      vertices.Add(new BoxVertex((normal + right - up) * _halfSize, normal));
      foreach (var corner in new[] { 0, 1, 2, 0, 2, 3 }) indices.Add((short)(first + corner));
    }

    Vertices = new VertexBuffer(device, BoxVertex.Declaration, VERTEX_COUNT, BufferUsage.WriteOnly);
    Vertices.SetData(vertices.ToArray());
    Indices = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Count, BufferUsage.WriteOnly);
    Indices.SetData(indices.ToArray());
  }

  public VertexBuffer Vertices { get; }

  public IndexBuffer Indices { get; }

  public void Dispose() {
    Vertices.Dispose();
    Indices.Dispose();
  }

  // FNA only has these overloads, which come from XNA. MonoGame keeps them, and suggests its own shorter ones.
#pragma warning disable CS0618
  /// <summary>Draws the box once, with the buffers and the effect that are set.</summary>
  public static void Draw(GraphicsDevice device)
    => device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, VERTEX_COUNT, 0, TRIANGLE_COUNT);

  /// <summary>Draws the box once per instance, with the buffers and the effect that are set.</summary>
  public static void DrawInstanced(GraphicsDevice device, int count)
    => device.DrawInstancedPrimitives(PrimitiveType.TriangleList, 0, 0, VERTEX_COUNT, 0, TRIANGLE_COUNT, count);
#pragma warning restore CS0618
}
