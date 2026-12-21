// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Frontier.Simulation;

namespace Frontier.Tests;

public sealed class ModuleSmokeTests {
  [Fact]
  public void Frontier_module_builds_world_with_zero_entities() {
    var runtime = new RuntimeBuilder().AddModule<FrontierModule>().Build();
    using var world = runtime.CreateWorld();

    Assert.Equal(0u, world.GetStatistics().EntityCount);
  }
}
