// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace CrowdSample.Simulation;

/// <summary>The area where the crowd walks, and the movement that both simulations share.</summary>
public static class Field {
  public const int WIDTH = 1280;
  public const int HEIGHT = 720;
  private const float SPEED = 60;

  /// <summary>Returns the same crowd on every call.</summary>
  public static IEnumerable<(Position Position, Velocity Velocity)> Spawn(int count) {
    var random = new Random(42);
    for (var index = 0; index < count; index++) {
      var position = new Position { X = random.NextSingle() * WIDTH, Y = random.NextSingle() * HEIGHT };
      var angle = random.NextSingle() * MathF.Tau;
      yield return (position, new Velocity { X = MathF.Cos(angle) * SPEED, Y = MathF.Sin(angle) * SPEED });
    }
  }

  /// <summary>Moves one walker and turns it around at the edge.</summary>
  public static void Walk(ref float x, ref float y, ref float velocityX, ref float velocityY, float seconds) {
    x += velocityX * seconds;
    y += velocityY * seconds;
    if (x is < 0 or > WIDTH) {
      velocityX = MathF.CopySign(velocityX, WIDTH / 2f - x);
    }

    if (y is < 0 or > HEIGHT) {
      velocityY = MathF.CopySign(velocityY, HEIGHT / 2f - y);
    }
  }
}
