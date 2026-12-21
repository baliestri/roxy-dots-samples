// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

namespace Roxy.Examples.Games.Core;

public sealed record GameActionDescriptor(GameAction Action, string Label, int Argument = 0);
