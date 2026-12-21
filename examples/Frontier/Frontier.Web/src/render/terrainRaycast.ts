import { mat4, vec4 } from 'gl-matrix';

export interface TerrainHit {
  readonly gx: number;
  readonly gz: number;
  readonly worldX: number;
  readonly worldY: number;
  readonly worldZ: number;
}

export class TerrainHeightField {
  private readonly invViewProj = mat4.create();

  constructor(
    readonly width: number,
    readonly height: number,
    readonly cellSize: number,
    readonly heights: Float32Array,
  ) {}

  static fromVertexBytes(vertexBytes: Uint8Array, width = 128, height = 128, cellSize = 1.5): TerrainHeightField {
    const heights = new Float32Array(width * height);
    const dv = new DataView(vertexBytes.buffer, vertexBytes.byteOffset, vertexBytes.byteLength);
    const count = Math.min(heights.length, Math.floor(vertexBytes.byteLength / 32));
    for (let i = 0; i < count; i++) {
      heights[i] = dv.getFloat32(i * 32 + 4, true);
    }
    return new TerrainHeightField(width, height, cellSize, heights);
  }

  static fromUniformHeight(width = 128, height = 128, cellSize = 1.5, y = 0): TerrainHeightField {
    const heights = new Float32Array(width * height);
    heights.fill(y);
    return new TerrainHeightField(width, height, cellSize, heights);
  }

  raycastNdc(ndcX: number, ndcY: number, viewProj: Float32Array): TerrainHit | null {
    if (!mat4.invert(this.invViewProj, viewProj)) {
      return null;
    }

    const p0 = vec4.fromValues(ndcX, ndcY, 0, 1);
    const p1 = vec4.fromValues(ndcX, ndcY, 0.9, 1);
    vec4.transformMat4(p0, p0, this.invViewProj);
    vec4.transformMat4(p1, p1, this.invViewProj);
    if (Math.abs(p0[3]) < 1e-6 || Math.abs(p1[3]) < 1e-6) {
      return null;
    }

    const ox = p0[0] / p0[3];
    const oy = p0[1] / p0[3];
    const oz = p0[2] / p0[3];
    let dx = p1[0] / p1[3] - ox;
    let dy = p1[1] / p1[3] - oy;
    let dz = p1[2] / p1[3] - oz;
    const len = Math.hypot(dx, dy, dz);
    if (len < 1e-6) {
      return null;
    }
    dx /= len;
    dy /= len;
    dz /= len;

    const maxDist = 420;
    const step = 1.0;
    let prevT = 0;
    let prevDiff = oy - this.sampleHeight(ox, oz);

    for (let t = step; t <= maxDist; t += step) {
      const wx = ox + dx * t;
      const wy = oy + dy * t;
      const wz = oz + dz * t;
      if (!this.isWithinWorld(wx, wz)) {
        prevT = t;
        prevDiff = wy - this.sampleHeight(wx, wz);
        continue;
      }

      const diff = wy - this.sampleHeight(wx, wz);
      if (prevDiff >= 0 && diff <= 0) {
        let lo = prevT;
        let hi = t;
        for (let iter = 0; iter < 8; iter++) {
          const mid = (lo + hi) * 0.5;
          const mx = ox + dx * mid;
          const my = oy + dy * mid;
          const mz = oz + dz * mid;
          if (my - this.sampleHeight(mx, mz) > 0) {
            lo = mid;
          } else {
            hi = mid;
          }
        }

        const hitT = (lo + hi) * 0.5;
        const hx = ox + dx * hitT;
        const hz = oz + dz * hitT;
        return this.snapToCell(hx, hz);
      }

      prevT = t;
      prevDiff = diff;
    }

    return null;
  }

  private isWithinWorld(worldX: number, worldZ: number): boolean {
    const halfW = (this.width - 1) * this.cellSize * 0.5;
    const halfH = (this.height - 1) * this.cellSize * 0.5;
    return worldX >= -halfW && worldX <= halfW && worldZ >= -halfH && worldZ <= halfH;
  }

  private snapToCell(worldX: number, worldZ: number): TerrainHit | null {
    const halfW = (this.width - 1) * this.cellSize * 0.5;
    const halfH = (this.height - 1) * this.cellSize * 0.5;
    const gx = Math.round((worldX + halfW) / this.cellSize);
    const gz = Math.round((worldZ + halfH) / this.cellSize);
    if (gx < 1 || gx >= this.width - 1 || gz < 1 || gz >= this.height - 1) {
      return null;
    }

    const sx = gx * this.cellSize - halfW;
    const sz = gz * this.cellSize - halfH;
    const sy = this.heights[gz * this.width + gx] ?? 0;
    return { gx, gz, worldX: sx, worldY: sy, worldZ: sz };
  }

  private sampleHeight(worldX: number, worldZ: number): number {
    const halfW = (this.width - 1) * this.cellSize * 0.5;
    const halfH = (this.height - 1) * this.cellSize * 0.5;
    const fx = (worldX + halfW) / this.cellSize;
    const fz = (worldZ + halfH) / this.cellSize;
    const x0 = Math.max(0, Math.min(this.width - 2, Math.floor(fx)));
    const z0 = Math.max(0, Math.min(this.height - 2, Math.floor(fz)));
    const tx = Math.max(0, Math.min(1, fx - x0));
    const tz = Math.max(0, Math.min(1, fz - z0));

    const h00 = this.heights[z0 * this.width + x0] ?? 0;
    const h10 = this.heights[z0 * this.width + x0 + 1] ?? 0;
    const h01 = this.heights[(z0 + 1) * this.width + x0] ?? 0;
    const h11 = this.heights[(z0 + 1) * this.width + x0 + 1] ?? 0;
    const hx0 = h00 + (h10 - h00) * tx;
    const hx1 = h01 + (h11 - h01) * tx;
    return hx0 + (hx1 - hx0) * tz;
  }
}
