// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering;
using Stride.Rendering.Colors;
using Stride.Rendering.Compositing;
using Stride.Rendering.Lights;
using Stride.Rendering.Materials;
using Stride.Rendering.Materials.ComputeColors;
using Stride.Rendering.ProceduralModels;

namespace CrowdSample;

/// <summary>The view, the lights, and the model, all created in code instead of Game Studio.</summary>
public sealed class CrowdScene {
  private readonly Entity _eye;

  public CrowdScene(Game game) {
    var camera = new CameraComponent { FarClipPlane = 2_000 };
    game.SceneSystem.GraphicsCompositor =
      GraphicsCompositorHelper.CreateDefault(false, camera: camera, clearColor: new Color(30, 34, 42));
    _eye = new Entity { camera };
    var sun = CreateLight(new LightDirectional { Color = new ColorRgbProvider(Color.White) }, 3);
    sun.Transform.Rotation = Quaternion.RotationX(MathUtil.DegreesToRadians(-60));
    var ambient = CreateLight(new LightAmbient { Color = new ColorRgbProvider(Color.White) }, 0.3f);
    var scene = game.SceneSystem.SceneInstance.RootScene;
    foreach (var entity in new[] { _eye, sun, ambient }) entity.Scene = scene;

    Model = CreateModel(game);
  }

  /// <summary>A box about the size of a person.</summary>
  public Model Model { get; }

  /// <summary>Moves the camera so that a square field of this half size fits.</summary>
  public void Frame(float halfExtent) {
    _eye.Transform.Position = new Vector3(0, halfExtent * 1.1f, halfExtent * 1.6f);
    _eye.Transform.Rotation = Quaternion.RotationX(-MathF.Atan2(1.1f, 1.6f));
  }

  private static Entity CreateLight(ILight light, float intensity)
    => [new LightComponent { Type = light, Intensity = intensity }];

  private static Model CreateModel(Game game) {
    var material = Material.New(game.GraphicsDevice, new MaterialDescriptor {
      Attributes = {
        Diffuse = new MaterialDiffuseMapFeature(new ComputeColor(new Color(242, 140, 64))),
        DiffuseModel = new MaterialDiffuseLambertModelFeature()
      }
    });
    var model = new Model();
    new CubeProceduralModel { Size = new Vector3(0.6f, 1.6f, 0.6f), MaterialInstance = { Material = material } }
      .Generate(game.Services, model);
    return model;
  }
}
