// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Simulation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CrowdSample.Drawing;

/// <summary>Uploads the poses to one buffer, and lets the GPU repeat the box for each of them.</summary>
public sealed class InstancedDrawing : ICrowdDrawing {
  private readonly static VertexDeclaration _poseDeclaration =
    new(new VertexElement(0, VertexElementFormat.Vector4, VertexElementUsage.TextureCoordinate, 1));

  private readonly VertexBufferBinding[] _bindings;
  private readonly GraphicsDevice _device;
  private readonly Effect _effect;
  private readonly BoxMesh _mesh;
  private readonly DynamicVertexBuffer _poses;
  private readonly EffectParameter _viewProjection;

  public InstancedDrawing(GraphicsDevice device, BoxMesh mesh, int count) {
    _device = device;
    _mesh = mesh;
    _effect = new Effect(device, ReadShader());
    _viewProjection = _effect.Parameters["ViewProjection"];
    _poses = new DynamicVertexBuffer(device, _poseDeclaration, count, BufferUsage.WriteOnly);
    _bindings = [new VertexBufferBinding(mesh.Vertices), new VertexBufferBinding(_poses, 0, 1)];
  }

  public void Draw(Pose[] poses, int count, in Matrix view, in Matrix projection) {
    _poses.SetData(poses, 0, count, SetDataOptions.Discard);
    _device.SetVertexBuffers(_bindings);
    _device.Indices = _mesh.Indices;
    _viewProjection.SetValue(view * projection);
    _effect.CurrentTechnique.Passes[0].Apply();
    BoxMesh.DrawInstanced(_device, count);
  }

  public void Dispose() {
    _poses.Dispose();
    _effect.Dispose();
  }

  // Each framework needs its own compiled form of Crowd.fx, which its project embeds under this name.
  private static byte[] ReadShader() {
    using var stream = typeof(InstancedDrawing).Assembly.GetManifestResourceStream("Crowd.fx") ??
                       throw new InvalidOperationException("The project does not embed the compiled shader.");
    var bytes = new byte[stream.Length];
    stream.ReadExactly(bytes);
    return bytes;
  }
}
