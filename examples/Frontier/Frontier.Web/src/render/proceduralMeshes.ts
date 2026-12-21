import type { IAssetCatalog, MeshGeometry } from './types';

function createBox(
  cx: number,
  cy: number,
  cz: number,
  sx: number,
  sy: number,
  sz: number,
  shade: number,
  verts: number[],
  indices: number[],
): void {
  const hx = sx * 0.5;
  const hy = sy * 0.5;
  const hz = sz * 0.5;

  const faces: Array<{ n: [number, number, number]; p: Array<[number, number, number]> }> = [
    {
      n: [0, 1, 0],
      p: [
        [-hx, hy, -hz],
        [-hx, hy, hz],
        [hx, hy, hz],
        [hx, hy, -hz],
      ],
    },
    {
      n: [0, -1, 0],
      p: [
        [-hx, -hy, hz],
        [-hx, -hy, -hz],
        [hx, -hy, -hz],
        [hx, -hy, hz],
      ],
    },
    {
      n: [0, 0, 1],
      p: [
        [-hx, -hy, hz],
        [hx, -hy, hz],
        [hx, hy, hz],
        [-hx, hy, hz],
      ],
    },
    {
      n: [0, 0, -1],
      p: [
        [hx, -hy, -hz],
        [-hx, -hy, -hz],
        [-hx, hy, -hz],
        [hx, hy, -hz],
      ],
    },
    {
      n: [1, 0, 0],
      p: [
        [hx, -hy, hz],
        [hx, -hy, -hz],
        [hx, hy, -hz],
        [hx, hy, hz],
      ],
    },
    {
      n: [-1, 0, 0],
      p: [
        [-hx, -hy, -hz],
        [-hx, -hy, hz],
        [-hx, hy, hz],
        [-hx, hy, -hz],
      ],
    },
  ];

  for (const face of faces) {
    const base = verts.length / 7;
    for (const [px, py, pz] of face.p) {
      verts.push(cx + px, cy + py, cz + pz, face.n[0], face.n[1], face.n[2], shade);
    }
    indices.push(base, base + 1, base + 2, base, base + 2, base + 3);
  }
}

function createPyramid(
  cx: number,
  baseY: number,
  cz: number,
  radius: number,
  height: number,
  sides: number,
  shade: number,
  verts: number[],
  indices: number[],
): void {
  const apex: [number, number, number] = [cx, baseY + height, cz];
  for (let i = 0; i < sides; i++) {
    const a0 = (i / sides) * Math.PI * 2;
    const a1 = ((i + 1) / sides) * Math.PI * 2;
    const p0: [number, number, number] = [cx + Math.cos(a0) * radius, baseY, cz + Math.sin(a0) * radius];
    const p1: [number, number, number] = [cx + Math.cos(a1) * radius, baseY, cz + Math.sin(a1) * radius];

    const ux = p1[0] - p0[0];
    const uy = p1[1] - p0[1];
    const uz = p1[2] - p0[2];
    const vx = apex[0] - p0[0];
    const vy = apex[1] - p0[1];
    const vz = apex[2] - p0[2];
    let nx = uy * vz - uz * vy;
    let ny = uz * vx - ux * vz;
    let nz = ux * vy - uy * vx;
    const len = Math.hypot(nx, ny, nz) || 1;
    nx /= len;
    ny /= len;
    nz /= len;

    const base = verts.length / 7;
    verts.push(p0[0], p0[1], p0[2], nx, ny, nz, shade);
    verts.push(p1[0], p1[1], p1[2], nx, ny, nz, shade);
    verts.push(apex[0], apex[1], apex[2], nx, ny, nz, shade);
    indices.push(base, base + 1, base + 2);
  }
}

function finalize(verts: number[], indices: number[]): MeshGeometry {
  return { vertices: new Float32Array(verts), indices: new Uint32Array(indices) };
}

export class ProceduralAssetCatalog implements IAssetCatalog {
  private readonly meshes = new Map<number, MeshGeometry>();

  constructor() {
    this.meshes.set(1, this.buildTree());
    this.meshes.set(2, this.buildRock());
    this.meshes.set(3, this.buildBush());
    this.meshes.set(4, this.buildCamp());
    this.meshes.set(5, this.buildColonist());
    this.meshes.set(6, this.buildGrass());
    this.meshes.set(7, this.buildScaffold());
    for (let lv = 1; lv <= 3; lv++) {
      this.meshes.set(7 + lv, this.buildHouse(lv));
      this.meshes.set(10 + lv, this.buildLumberMill(lv));
      this.meshes.set(13 + lv, this.buildMasonry(lv));
      this.meshes.set(16 + lv, this.buildBakery(lv));
      this.meshes.set(19 + lv, this.buildWarehouse(lv));
      this.meshes.set(22 + lv, this.buildMarket(lv));
    }
  }

  getMesh(meshId: number): MeshGeometry {
    return this.meshes.get(meshId) ?? this.meshes.get(2)!;
  }

  getMeshIds(): readonly number[] {
    return Array.from(this.meshes.keys());
  }

  private buildTree(): MeshGeometry {
    const v: number[] = [];
    const idx: number[] = [];
    createBox(0, 0.75, 0, 0.34, 1.5, 0.34, 0.42, v, idx);
    createPyramid(0, 1.25, 0, 1.1, 1.75, 6, 1.0, v, idx);
    createPyramid(0, 2.2, 0, 0.85, 1.45, 6, 1.12, v, idx);
    return finalize(v, idx);
  }

  private buildRock(): MeshGeometry {
    const v: number[] = [];
    const idx: number[] = [];
    createBox(0, 0.4, 0, 1.2, 0.8, 1.0, 0.95, v, idx);
    createPyramid(0.15, 0.65, -0.1, 0.65, 0.65, 5, 1.05, v, idx);
    return finalize(v, idx);
  }

  private buildBush(): MeshGeometry {
    const v: number[] = [];
    const idx: number[] = [];
    createBox(0, 0.35, 0, 0.85, 0.7, 0.85, 0.95, v, idx);
    createBox(0.2, 0.52, 0.15, 0.45, 0.45, 0.45, 1.15, v, idx);
    return finalize(v, idx);
  }

  private buildCamp(): MeshGeometry {
    const v: number[] = [];
    const idx: number[] = [];
    createBox(0, 0.15, 0, 2.2, 0.3, 2.2, 0.55, v, idx);
    createPyramid(-0.6, 0.3, -0.45, 0.72, 1.1, 4, 1.0, v, idx);
    createBox(0.55, 0.45, 0.45, 0.55, 0.5, 0.55, 0.75, v, idx);
    return finalize(v, idx);
  }

  private buildColonist(): MeshGeometry {
    const v: number[] = [];
    const idx: number[] = [];
    createBox(0, 0.55, 0, 0.48, 0.85, 0.36, 0.98, v, idx);
    createBox(0, 1.18, 0, 0.38, 0.38, 0.38, 1.15, v, idx);
    return finalize(v, idx);
  }

  private buildGrass(): MeshGeometry {
    const v: number[] = [];
    const idx: number[] = [];
    createPyramid(0, 0, 0, 0.32, 0.55, 3, 1.0, v, idx);
    return finalize(v, idx);
  }

  private buildScaffold(): MeshGeometry {
    const v: number[] = [];
    const idx: number[] = [];
    createBox(0, 0.08, 0, 3.0, 0.16, 3.0, 0.65, v, idx);
    const corners: Array<[number, number]> = [
      [-1.25, -1.25],
      [1.25, -1.25],
      [-1.25, 1.25],
      [1.25, 1.25],
    ];
    for (const [x, z] of corners) {
      createBox(x, 1.1, z, 0.16, 2.0, 0.16, 0.85, v, idx);
    }
    createBox(0, 1.85, -1.25, 2.6, 0.14, 0.14, 0.92, v, idx);
    createBox(0, 1.85, 1.25, 2.6, 0.14, 0.14, 0.92, v, idx);
    createBox(-1.25, 1.85, 0, 0.14, 0.14, 2.6, 0.92, v, idx);
    createBox(1.25, 1.85, 0, 0.14, 0.14, 2.6, 0.92, v, idx);
    return finalize(v, idx);
  }

  private buildHouse(level: number): MeshGeometry {
    const v: number[] = [];
    const idx: number[] = [];
    createBox(0, 0.1, 0, 3.0, 0.2, 3.0, 0.62, v, idx);
    createBox(0, 0.9, 0, 2.1, 1.4, 1.8, 0.94, v, idx);
    createPyramid(0, 1.6, 0, 1.65, 1.1, 4, 1.08, v, idx);
    if (level >= 2) {
      createBox(-1.15, 0.65, 0.2, 0.9, 0.9, 1.2, 0.88, v, idx);
      createPyramid(-1.15, 1.1, 0.2, 0.78, 0.65, 4, 1.04, v, idx);
    }
    if (level >= 3) {
      createBox(0.6, 1.9, -0.5, 0.4, 1.1, 0.4, 0.72, v, idx);
      createBox(0, 2.15, 0.45, 0.7, 0.6, 0.7, 0.98, v, idx);
      createPyramid(0, 2.45, 0.45, 0.6, 0.55, 4, 1.12, v, idx);
    }
    return finalize(v, idx);
  }

  private buildLumberMill(level: number): MeshGeometry {
    const v: number[] = [];
    const idx: number[] = [];
    createBox(0, 0.1, 0, 3.2, 0.2, 3.0, 0.6, v, idx);
    createBox(-0.2, 0.85, 0, 2.0, 1.3, 1.6, 0.9, v, idx);
    createBox(-0.2, 1.62, 0, 2.2, 0.24, 1.85, 1.05, v, idx);
    createBox(1.1, 0.42, 0.4, 0.7, 0.42, 1.2, 0.74, v, idx);
    if (level >= 2) {
      createBox(1.1, 0.82, 0.4, 0.55, 0.36, 1.0, 0.82, v, idx);
      createBox(-0.4, 0.95, 1.1, 1.1, 1.5, 0.45, 0.96, v, idx);
    }
    if (level >= 3) {
      createPyramid(-0.2, 1.74, 0, 1.35, 0.95, 4, 1.08, v, idx);
      createBox(0.95, 1.05, -0.75, 0.8, 1.7, 0.8, 0.86, v, idx);
    }
    return finalize(v, idx);
  }

  private buildMasonry(level: number): MeshGeometry {
    const v: number[] = [];
    const idx: number[] = [];
    createBox(0, 0.14, 0, 3.2, 0.28, 3.2, 0.72, v, idx);
    createBox(-0.3, 0.85, -0.2, 1.8, 1.15, 1.8, 0.94, v, idx);
    createBox(0.9, 0.55, 0.8, 0.75, 0.65, 0.75, 0.86, v, idx);
    if (level >= 2) {
      createBox(0.85, 1.5, -0.8, 0.3, 2.4, 0.3, 0.78, v, idx);
      createBox(0.35, 2.55, -0.8, 1.2, 0.2, 0.25, 0.92, v, idx);
    }
    if (level >= 3) {
      createBox(-0.3, 1.7, -0.2, 1.1, 0.6, 1.1, 1.02, v, idx);
      createPyramid(-0.3, 2.0, -0.2, 0.82, 0.75, 4, 1.1, v, idx);
    }
    return finalize(v, idx);
  }

  private buildBakery(level: number): MeshGeometry {
    const v: number[] = [];
    const idx: number[] = [];
    createBox(0, 0.1, 0, 3.0, 0.2, 3.0, 0.64, v, idx);
    createBox(0, 0.8, 0, 2.0, 1.2, 1.9, 0.96, v, idx);
    createPyramid(0, 1.4, 0, 1.5, 0.9, 4, 1.08, v, idx);
    createBox(0.9, 1.15, -0.5, 0.48, 1.9, 0.48, 0.78, v, idx);
    if (level >= 2) {
      createBox(-1.1, 0.55, 0.4, 0.75, 0.75, 0.9, 0.9, v, idx);
      createBox(0.9, 2.25, -0.5, 0.58, 0.3, 0.58, 0.84, v, idx);
    }
    if (level >= 3) {
      createBox(0, 0.9, 1.1, 1.4, 1.1, 0.6, 1.02, v, idx);
      createPyramid(0, 1.45, 1.1, 0.9, 0.65, 4, 1.12, v, idx);
    }
    return finalize(v, idx);
  }

  private buildWarehouse(level: number): MeshGeometry {
    const v: number[] = [];
    const idx: number[] = [];
    createBox(0, 0.12, 0, 3.4, 0.24, 3.4, 0.6, v, idx);
    createBox(0, 0.95, 0, 2.5, 1.45, 2.4, 0.92, v, idx);
    createPyramid(0, 1.68, 0, 2.0, 0.95, 4, 1.02, v, idx);
    if (level >= 2) {
      createBox(1.3, 0.65, 0.8, 0.7, 0.8, 0.7, 0.85, v, idx);
      createBox(-1.3, 0.65, -0.8, 0.7, 0.8, 0.7, 0.85, v, idx);
    }
    if (level >= 3) {
      createBox(0, 1.9, 0, 1.4, 0.7, 1.4, 1.0, v, idx);
      createPyramid(0, 2.25, 0, 1.15, 0.8, 4, 1.12, v, idx);
    }
    return finalize(v, idx);
  }

  private buildMarket(level: number): MeshGeometry {
    const v: number[] = [];
    const idx: number[] = [];
    createBox(0, 0.1, 0, 3.4, 0.2, 3.4, 0.72, v, idx);
    createBox(-0.7, 0.65, -0.4, 1.2, 0.9, 1.1, 0.95, v, idx);
    createPyramid(-0.7, 1.1, -0.4, 0.95, 0.65, 4, 1.12, v, idx);
    if (level >= 2) {
      createBox(0.8, 0.65, 0.5, 1.2, 0.9, 1.1, 0.92, v, idx);
      createPyramid(0.8, 1.1, 0.5, 0.95, 0.65, 4, 1.08, v, idx);
    }
    if (level >= 3) {
      createBox(0, 1.25, 0, 1.1, 2.1, 1.1, 0.98, v, idx);
      createPyramid(0, 2.3, 0, 1.05, 1.0, 6, 1.16, v, idx);
    }
    return finalize(v, idx);
  }
}
