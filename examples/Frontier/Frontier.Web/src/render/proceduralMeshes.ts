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
  }

  getMesh(meshId: number): MeshGeometry {
    return this.meshes.get(meshId) ?? this.meshes.get(2)!;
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
}
