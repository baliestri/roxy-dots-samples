// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample;
using CrowdSample.Measurement;

BenchmarkOptions? benchmark;
try {
  benchmark = BenchmarkOptions.Parse(args);
}
catch (ArgumentException exception) {
  Console.Error.WriteLine(exception.Message);
  return 1;
}

using var game = new CrowdGame(benchmark);
game.Run();
if (game.Failure is null) {
  return 0;
}

Console.Error.WriteLine(game.Failure);
return 1;
