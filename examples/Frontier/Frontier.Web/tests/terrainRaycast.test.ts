import { mat4 } from 'gl-matrix';
import { describe, expect, it } from 'vitest';
import { ProceduralAssetCatalog } from '../src/render/proceduralMeshes';
import { TerrainHeightField } from '../src/render/terrainRaycast';

describe('TerrainHeightField and tiered meshes', () => {
  it('catalog exposes all 25 meshes with progressive building tier geometry', () => {
    const catalog = new ProceduralAssetCatalog();
    expect(catalog.getMeshIds().length).toBe(25);
    for (let base = 8; base <= 23; base += 3) {
      expect(catalog.getMesh(base + 1).vertices.length).toBeGreaterThan(catalog.getMesh(base).vertices.length);
      expect(catalog.getMesh(base + 2).vertices.length).toBeGreaterThan(catalog.getMesh(base + 1).vertices.length);
    }
  });

  it('raycasts center screen onto flat island cell', () => {
    const field = TerrainHeightField.fromUniformHeight(128, 128, 1.5, 2.0);
    const viewProj = mat4.create();
    const view = mat4.create();
    const proj = mat4.create();
    mat4.perspective(proj, Math.PI / 5, 1, 0.5, 400);
    mat4.lookAt(view, [0, 40, 40], [0, 2, 0], [0, 1, 0]);
    mat4.multiply(viewProj, proj, view);

    const hit = field.raycastNdc(0, 0, viewProj as Float32Array);
    expect(hit).not.toBeNull();
    expect(hit!.worldY).toBeCloseTo(2.0, 1);
  });
});
