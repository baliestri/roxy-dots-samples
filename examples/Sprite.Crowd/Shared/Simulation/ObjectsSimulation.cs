// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Drawing;

namespace CrowdSample.Simulation;

/// <summary>Keeps the crowd as one object per walker, and moves them in a loop.</summary>
public sealed class ObjectsSimulation : ICrowdSimulation {
  private readonly WalkerObject[] _walkers;

  public ObjectsSimulation(int count)
    => _walkers = [.. Field.Spawn(count).Select(walker => new WalkerObject(walker.Position, walker.Velocity))];

  public void Step(float seconds) {
    foreach (var walker in _walkers) walker.Step(seconds);
  }

  public void Draw(ICrowdCanvas canvas) {
    foreach (var walker in _walkers) canvas.Draw(walker.X, walker.Y);
  }

  public void Dispose() { }

  private sealed class WalkerObject(Position position, Velocity velocity) {
    private float _velocityX = velocity.X;
    private float _velocityY = velocity.Y;
    private float _x = position.X;
    private float _y = position.Y;

    public float X => _x;
    public float Y => _y;

    public void Step(float seconds)
      => Field.Walk(ref _x, ref _y, ref _velocityX, ref _velocityY, seconds);
  }
}
