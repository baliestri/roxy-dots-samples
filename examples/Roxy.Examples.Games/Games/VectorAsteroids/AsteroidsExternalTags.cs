// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Roxy.Examples.Games.Games.VectorAsteroids;

internal static class AsteroidsExternalTags {
  [Tag]
  [StructLayout(LayoutKind.Sequential)]
  internal readonly struct ExternalAsteroidTag : IComponent;

  [Component]
  [StructLayout(LayoutKind.Sequential)]
  internal struct AsteroidWaveSeed<T>(T seedValue) : IComponent where T : unmanaged {
    public T SeedValue = seedValue;
  }
}
