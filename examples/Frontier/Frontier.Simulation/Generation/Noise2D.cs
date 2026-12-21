// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Frontier.Simulation.Generation;

public static class Noise2D {
  private static uint Hash(int x, int y, uint seed) {
    unchecked {
      var h = seed ^ (uint)(x * 374761393) ^ (uint)(y * 668265263);
      h = (h ^ h >> 13) * 1274126177u;
      return h ^ h >> 16;
    }
  }

  public static float Hash01(int x, int y, uint seed)
    => (Hash(x, y, seed) & 0x00FFFFFFu) / 16777216f;

  private static float ValueNoise(float x, float y, uint seed) {
    var ix = (int)MathF.Floor(x);
    var iy = (int)MathF.Floor(y);
    var fx = x - ix;
    var fy = y - iy;

    var ux = fx * fx * (3f - 2f * fx);
    var uy = fy * fy * (3f - 2f * fy);

    var a = Hash01(ix, iy, seed);
    var b = Hash01(ix + 1, iy, seed);
    var c = Hash01(ix, iy + 1, seed);
    var d = Hash01(ix + 1, iy + 1, seed);

    var ab = a + (b - a) * ux;
    var cd = c + (d - c) * ux;
    return ab + (cd - ab) * uy;
  }

  public static float Fbm(float x, float y, uint seed, int octaves = 4) {
    var sum = 0f;
    var amp = 0.5f;
    var freq = 1f;
    var norm = 0f;

    for (var i = 0; i < octaves; i++) {
      sum += ValueNoise(x * freq, y * freq, seed + (uint)(i * 1013)) * amp;
      norm += amp;
      amp *= 0.5f;
      freq *= 2.03f;
    }

    return norm > 0f ? sum / norm : 0f;
  }
}
