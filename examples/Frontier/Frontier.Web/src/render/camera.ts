import { mat4, vec3 } from 'gl-matrix';

export class IsometricCamera {
  readonly target = vec3.fromValues(0, 1.5, 0);
  azimuth = Math.PI * 0.25;
  pitch = 0.62;
  distance = 52;

  private readonly view = mat4.create();
  private readonly proj = mat4.create();
  private readonly viewProj = mat4.create();
  private readonly eye = vec3.create();

  pan(localRight: number, localForward: number): void {
    const cosA = Math.cos(this.azimuth);
    const sinA = Math.sin(this.azimuth);
    const rightX = cosA;
    const rightZ = -sinA;
    const fwdX = -sinA;
    const fwdZ = -cosA;

    this.target[0] = Math.max(-90, Math.min(90, this.target[0] + rightX * localRight + fwdX * localForward));
    this.target[2] = Math.max(-90, Math.min(90, this.target[2] + rightZ * localRight + fwdZ * localForward));
  }

  rotate(deltaRadians: number): void {
    this.azimuth += deltaRadians;
  }

  zoomBy(delta: number): void {
    this.distance = Math.max(18, Math.min(140, this.distance + delta));
  }

  computeMatrices(aspect: number): {
    viewProj: Float32Array;
    cameraPos: [number, number, number];
    targetPos: [number, number, number];
  } {
    const cosP = Math.cos(this.pitch);
    const sinP = Math.sin(this.pitch);
    const sinA = Math.sin(this.azimuth);
    const cosA = Math.cos(this.azimuth);

    this.eye[0] = this.target[0] + this.distance * cosP * sinA;
    this.eye[1] = this.target[1] + this.distance * sinP;
    this.eye[2] = this.target[2] + this.distance * cosP * cosA;

    mat4.lookAt(this.view, this.eye, this.target, [0, 1, 0]);
    mat4.perspective(this.proj, (34 * Math.PI) / 180, Math.max(0.1, aspect), 0.5, 420);
    mat4.multiply(this.viewProj, this.proj, this.view);

    return {
      viewProj: new Float32Array(this.viewProj),
      cameraPos: [this.eye[0], this.eye[1], this.eye[2]],
      targetPos: [this.target[0], this.target[1], this.target[2]],
    };
  }
}
