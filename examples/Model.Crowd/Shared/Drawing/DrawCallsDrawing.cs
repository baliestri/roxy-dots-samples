// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Simulation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CrowdSample.Drawing;

/// <summary>Draws the box again for each walker, with the effect that the framework includes.</summary>
public sealed class DrawCallsDrawing : ICrowdDrawing {
  private readonly GraphicsDevice _device;
  private readonly BasicEffect _effect;
  private readonly BoxMesh _mesh;

  public DrawCallsDrawing(GraphicsDevice device, BoxMesh mesh) {
    _device = device;
    _mesh = mesh;

    // The same light and color as Crowd.fx.
    _effect = new BasicEffect(device) {
      DiffuseColor = new Vector3(0.95f, 0.55f, 0.25f),
      SpecularColor = Vector3.Zero,
      AmbientLightColor = new Vector3(0.35f),
      LightingEnabled = true,
      PreferPerPixelLighting = true
    };
    _effect.DirectionalLight0.Enabled = true;
    _effect.DirectionalLight0.DiffuseColor = new Vector3(0.65f);
    _effect.DirectionalLight0.SpecularColor = Vector3.Zero;
    _effect.DirectionalLight0.Direction = -Vector3.Normalize(new Vector3(0.3f, 1, 0.6f));
  }

  public void Draw(Pose[] poses, int count, in Matrix view, in Matrix projection) {
    _device.SetVertexBuffer(_mesh.Vertices);
    _device.Indices = _mesh.Indices;
    _effect.View = view;
    _effect.Projection = projection;
    foreach (ref readonly var pose in poses.AsSpan(0, count)) {
      _effect.World = new Matrix(
        pose.Cos, 0, -pose.Sin, 0,
        0, 1, 0, 0,
        pose.Sin, 0, pose.Cos, 0,
        pose.X, 0, pose.Z, 1);
      _effect.CurrentTechnique.Passes[0].Apply();
      BoxMesh.Draw(_device);
    }
  }

  public void Dispose()
    => _effect.Dispose();
}
