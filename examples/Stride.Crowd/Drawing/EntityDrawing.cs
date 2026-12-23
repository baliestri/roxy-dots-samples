// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Simulation;
using Roxy.Entities;
using Roxy.Entities.Stride;
using Stride.Engine;
using Stride.Rendering;
using SceneEntity = Stride.Engine.Entity;

namespace CrowdSample.Drawing;

/// <summary>Draws each walker with its own Stride entity.</summary>
public sealed class EntityDrawing : ICrowdDrawing {
  private readonly QueryColumn<InstanceTransform> _column;
  private readonly TransformComponent[] _items;
  private readonly PreparedQuery _query;
  private readonly Scene _root;
  private readonly Scene _scene = new();

  public EntityDrawing(Game game, CrowdSimulation simulation, Model model) {
    _query = simulation.World.Query().All<Walker>().Read<InstanceTransform>().Prepare();
    _column = _query.Column<InstanceTransform>();
    _items = new TransformComponent[simulation.Count];
    for (var index = 0; index < _items.Length; index++) {
      var item = new SceneEntity { new ModelComponent(model) };
      // The matrix is written directly, which is cheaper than a position, a rotation, and a scale.
      item.Transform.UseTRS = false;
      _items[index] = item.Transform;
      _scene.Entities.Add(item);
    }

    _root = game.SceneSystem.SceneInstance.RootScene;
    _root.Children.Add(_scene);
  }

  public int VisibleCount { get; private set; }

  // The crowd never changes, so the rows keep their order and each Stride entity keeps its walker.
  public void Sync() {
    using var scope = _query.Read();
    var index = 0;
    foreach (var chunk in scope)
      foreach (ref readonly var transform in chunk.Read(_column))
        _items[index++].LocalMatrix = transform.ToMatrix();

    VisibleCount = index;
  }

  public void Dispose()
    => _root.Children.Remove(_scene);
}
