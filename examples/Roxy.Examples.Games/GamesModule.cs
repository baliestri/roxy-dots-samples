// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Roxy.Examples.Games.Games.VectorAsteroids;

namespace Roxy.Examples.Games;

[Module]
[Registers<AsteroidsExternalTags.AsteroidWaveSeed<uint>>]
public partial struct GamesModule;
