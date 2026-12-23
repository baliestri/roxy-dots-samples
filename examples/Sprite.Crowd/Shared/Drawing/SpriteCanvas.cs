// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Simulation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CrowdSample.Drawing;

/// <summary>Draws each walker as a small square, all in one <see cref="SpriteBatch" />.</summary>
public sealed class SpriteCanvas : ICrowdCanvas, IDisposable {
  private const float SIZE = 3;

  private readonly static Color _color = new(242, 140, 64);

  private readonly SpriteBatch _batch;
  private readonly Texture2D _pixel;

  public SpriteCanvas(GraphicsDevice device) {
    _batch = new SpriteBatch(device);
    _pixel = new Texture2D(device, 1, 1);
    _pixel.SetData([Color.White]);
  }

  /// <summary>How many walkers the last <see cref="Draw(ICrowdSimulation)" /> showed.</summary>
  public int VisibleCount { get; private set; }

  public void Draw(float x, float y) {
    _batch.Draw(_pixel, new Vector2(x, y), null, _color, 0, Vector2.Zero, SIZE, SpriteEffects.None, 0);
    VisibleCount++;
  }

  public void Dispose() {
    _pixel.Dispose();
    _batch.Dispose();
  }

  public void Draw(ICrowdSimulation simulation) {
    VisibleCount = 0;
    _batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.PointClamp, DepthStencilState.None,
      RasterizerState.CullNone);
    simulation.Draw(this);
    _batch.End();
  }
}
