// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Simulation;
using Godot;
using Roxy.Entities;
using Roxy.Entities.Godot;

namespace CrowdSample.Drawing;

/// <summary>Draws each entity with its own <see cref="MeshInstance3D" />.</summary>
public sealed class NodeDrawing : ICrowdDrawing {
  private readonly QueryColumn<InstanceTransform> _column;
  private readonly MeshInstance3D[] _nodes;
  private readonly PreparedQuery _query;
  private readonly Node3D _root = new();

  public NodeDrawing(Node parent, CrowdSimulation simulation, Mesh mesh) {
    _query = simulation.World.Query().All<Walker>().Read<InstanceTransform>().Prepare();
    _column = _query.Column<InstanceTransform>();
    _nodes = new MeshInstance3D[simulation.Count];
    for (var index = 0; index < _nodes.Length; index++) {
      _nodes[index] = new MeshInstance3D { Mesh = mesh };
      _root.AddChild(_nodes[index]);
    }

    // Adding the finished branch at once is faster than adding each Node to the running tree.
    parent.AddChild(_root);
  }

  public int VisibleCount { get; private set; }

  // The crowd never changes, so the rows keep their order and each Node keeps its entity.
  public void Sync() {
    using var scope = _query.Read();
    var index = 0;
    foreach (var chunk in scope)
      foreach (ref readonly var transform in chunk.Read(_column))
        _nodes[index++].Transform = transform.ToTransform();

    VisibleCount = index;
  }

  public void Dispose()
    => _root.Free();
}
