// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Simulation;
using Roxy.Entities.Stride;
using Stride.Engine;
using Stride.Rendering;

namespace CrowdSample.Drawing;

/// <summary>Draws the whole crowd through one instanced <see cref="Model" />.</summary>
public sealed class InstancedDrawing : ICrowdDrawing {
  private readonly CrowdRenderer<Walker> _crowd;
  private readonly Entity _entity;

  public InstancedDrawing(Game game, CrowdSimulation simulation, Model model) {
    var component = new ModelComponent(model);
    _entity = new Entity { component };
    _entity.Scene = game.SceneSystem.SceneInstance.RootScene;
    _crowd = new CrowdRenderer<Walker>(simulation.World, game, component, simulation.Count);
  }

  public int VisibleCount => _crowd.VisibleCount;

  public void Sync()
    => _crowd.Sync();

  public void Dispose() {
    _crowd.Dispose();
    _entity.Scene = null;
  }
}
