// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using CrowdSample.Simulation;
using Godot;
using Roxy.Entities.Godot;

namespace CrowdSample.Drawing;

/// <summary>Draws the whole crowd through one <see cref="MultiMesh" />.</summary>
public sealed class MultiMeshDrawing : ICrowdDrawing {
  private readonly CrowdRenderer<Walker> _crowd;
  private readonly MultiMeshInstance3D _node;

  public MultiMeshDrawing(Node parent, CrowdSimulation simulation, Mesh mesh) {
    var half = simulation.HalfExtent + 2;
    var multiMesh = new MultiMesh {
      TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
      Mesh = mesh,
      // Fixed bounds that cover the crowd save the engine from recalculating them on every upload.
      CustomAabb = new Aabb(new Vector3(-half, -2, -half), new Vector3(half * 2, 4, half * 2))
    };
    _node = new MultiMeshInstance3D { Multimesh = multiMesh };
    parent.AddChild(_node);
    _crowd = new CrowdRenderer<Walker>(simulation.World, multiMesh, simulation.Count);
  }

  public int VisibleCount => _crowd.VisibleCount;

  public void Sync()
    => _crowd.Sync();

  public void Dispose() {
    _crowd.Dispose();
    _node.Free();
  }
}
