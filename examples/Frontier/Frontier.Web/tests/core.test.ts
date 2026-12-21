import { describe, expect, it } from 'vitest';
import { IsometricCamera } from '../src/render/camera';
import { ProceduralAssetCatalog } from '../src/render/proceduralMeshes';
import { INSTANCE_STRIDE_FLOATS, readEnvironmentState } from '../src/wasm/frontierClient';

describe('Frontier.Web core contracts', () => {
  it('decodes environment buffer matching 80-byte C# RenderEnvironmentState', () => {
    const buffer = new ArrayBuffer(80);
    const f32 = new Float32Array(buffer);
    const u32 = new Uint32Array(buffer);
    f32[0] = 0.5;
    f32[1] = 12.25;
    f32[2] = 0.0;
    f32[3] = 0.005;
    f32[4] = 0.3;
    f32[5] = 0.9;
    f32[6] = -0.3;
    f32[7] = 1.4;
    u32[15] = 2;
    u32[19] = 9;

    const env = readEnvironmentState(f32, u32, 0);
    expect(INSTANCE_STRIDE_FLOATS).toBe(12);
    expect(env.timeOfDay).toBeCloseTo(0.5);
    expect(env.sunIntensity).toBeCloseTo(1.4);
    expect(env.weatherKind).toBe(2);
    expect(env.selectedPickingId).toBe(9);
  });

  it('builds procedural meshes for all M1 MeshKind IDs and clamps camera zoom', () => {
    const catalog = new ProceduralAssetCatalog();
    for (const id of [1, 2, 3, 4, 5, 6]) {
      const mesh = catalog.getMesh(id);
      expect(mesh.vertices.length).toBeGreaterThan(0);
      expect(mesh.indices.length).toBeGreaterThan(0);
    }

    const cam = new IsometricCamera();
    cam.zoomBy(-1000);
    expect(cam.distance).toBeGreaterThanOrEqual(18);
    cam.zoomBy(1000);
    expect(cam.distance).toBeLessThanOrEqual(140);
  });
});
