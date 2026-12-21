import { mat4, vec3 } from 'gl-matrix';
import { INSTANCE_STRIDE_BYTES } from '../wasm/frontierClient';
import instancedWgsl from './shaders/instanced.wgsl?raw';
import pickingWgsl from './shaders/picking.wgsl?raw';
import shadowWgsl from './shaders/shadow.wgsl?raw';
import terrainWgsl from './shaders/terrain.wgsl?raw';
import waterWgsl from './shaders/water.wgsl?raw';
import type { IAssetCatalog, IRenderBackend, MeshBatchView, RenderFrameInputs } from './types';

interface GpuMeshBuffers {
  readonly vertexBuffer: GPUBuffer;
  readonly indexBuffer: GPUBuffer;
  readonly indexCount: number;
}

const SHADOW_SIZE = 2048;
const FRAME_UNIFORM_BYTES = 224;

export class WebGpuBackend implements IRenderBackend {
  readonly name = 'WebGPU';

  private canvas!: HTMLCanvasElement;
  private device!: GPUDevice;
  private context!: GPUCanvasContext;
  private format!: GPUTextureFormat;

  private shadowTexture!: GPUTexture;
  private shadowView!: GPUTextureView;
  private depthTexture!: GPUTexture;
  private depthView!: GPUTextureView;
  private pickingTexture!: GPUTexture;
  private pickingView!: GPUTextureView;
  private pickingDepthTexture!: GPUTexture;
  private pickingDepthView!: GPUTextureView;
  private pickingReadback!: GPUBuffer;

  private frameUniformBuffer!: GPUBuffer;
  private shadowUniformBuffer!: GPUBuffer;
  private frameBindGroup!: GPUBindGroup;
  private shadowBindGroup!: GPUBindGroup;
  private waterBindGroup!: GPUBindGroup;
  private pickingBindGroup!: GPUBindGroup;

  private shadowTerrainPipeline!: GPURenderPipeline;
  private shadowInstancedPipeline!: GPURenderPipeline;
  private terrainPipeline!: GPURenderPipeline;
  private instancedPipeline!: GPURenderPipeline;
  private ghostPipeline!: GPURenderPipeline;
  private waterPipeline!: GPURenderPipeline;
  private pickingPipeline!: GPURenderPipeline;

  private terrainVertexBuffer: GPUBuffer | null = null;
  private terrainIndexBuffer: GPUBuffer | null = null;
  private terrainIndexCount = 0;

  private instanceBuffer: GPUBuffer | null = null;
  private ghostInstanceBuffer!: GPUBuffer;
  private instanceCapacityBytes = 0;
  private lastBatches: readonly MeshBatchView[] = [];

  private readonly meshes = new Map<number, GpuMeshBuffers>();
  private readonly ghostData = new ArrayBuffer(INSTANCE_STRIDE_BYTES);
  private readonly ghostF32 = new Float32Array(this.ghostData);
  private readonly ghostU32 = new Uint32Array(this.ghostData);
  private readonly uniformData = new ArrayBuffer(FRAME_UNIFORM_BYTES);
  private readonly uniformF32 = new Float32Array(this.uniformData);
  private readonly shadowUniformData = new Float32Array(20);
  private readonly lightView = mat4.create();
  private readonly lightProj = mat4.create();
  private readonly lightViewProj = mat4.create();
  private deviceLostHandler: ((info: GPUDeviceLostInfo) => void) | null = null;

  onDeviceLost(handler: (info: GPUDeviceLostInfo) => void): void {
    this.deviceLostHandler = handler;
  }

  async initialize(canvas: HTMLCanvasElement, catalog: IAssetCatalog): Promise<void> {
    if (!('gpu' in navigator) || !navigator.gpu) {
      throw new Error('WebGPU is not supported in this browser.');
    }

    const adapter = await navigator.gpu.requestAdapter({ powerPreference: 'high-performance' });
    if (!adapter) {
      throw new Error('Unable to acquire a WebGPU graphics adapter.');
    }

    this.device = await adapter.requestDevice();
    void this.device.lost.then((info) => {
      this.deviceLostHandler?.(info);
    });

    const ctx = canvas.getContext('webgpu');
    if (!ctx) {
      throw new Error('Unable to acquire WebGPU canvas context.');
    }

    this.canvas = canvas;
    this.context = ctx;
    this.format = navigator.gpu.getPreferredCanvasFormat();
    this.context.configure({ device: this.device, format: this.format, alphaMode: 'opaque' });

    this.createStaticResources(catalog);
    this.createSizeDependentTextures(Math.max(1, canvas.width), Math.max(1, canvas.height));
  }

  uploadTerrain(vertices: Uint8Array, indices: Uint8Array, indexCount: number): void {
    this.terrainVertexBuffer?.destroy();
    this.terrainIndexBuffer?.destroy();

    this.terrainVertexBuffer = this.device.createBuffer({
      size: Math.max(32, vertices.byteLength),
      usage: GPUBufferUsage.VERTEX | GPUBufferUsage.COPY_DST,
    });
    this.device.queue.writeBuffer(
      this.terrainVertexBuffer,
      0,
      vertices.buffer,
      vertices.byteOffset,
      vertices.byteLength,
    );

    this.terrainIndexBuffer = this.device.createBuffer({
      size: Math.max(4, indices.byteLength),
      usage: GPUBufferUsage.INDEX | GPUBufferUsage.COPY_DST,
    });
    this.device.queue.writeBuffer(this.terrainIndexBuffer, 0, indices.buffer, indices.byteOffset, indices.byteLength);
    this.terrainIndexCount = indexCount;
  }

  resize(width: number, height: number): void {
    const w = Math.max(1, Math.floor(width));
    const h = Math.max(1, Math.floor(height));
    if (this.canvas.width === w && this.canvas.height === h) {
      return;
    }
    this.canvas.width = w;
    this.canvas.height = h;
    this.createSizeDependentTextures(w, h);
  }

  renderFrame(frame: RenderFrameInputs): void {
    if (!this.terrainVertexBuffer || !this.terrainIndexBuffer || this.terrainIndexCount === 0) {
      return;
    }

    this.ensureInstanceCapacity(Math.max(INSTANCE_STRIDE_BYTES, frame.instanceBytes.byteLength));
    if (frame.instanceBytes.byteLength > 0 && this.instanceBuffer) {
      this.device.queue.writeBuffer(
        this.instanceBuffer,
        0,
        frame.instanceBytes.buffer,
        frame.instanceBytes.byteOffset,
        frame.instanceBytes.byteLength,
      );
    }
    this.lastBatches = frame.batches;

    this.updateUniforms(frame);

    const encoder = this.device.createCommandEncoder();

    const shadowPass = encoder.beginRenderPass({
      colorAttachments: [],
      depthStencilAttachment: {
        view: this.shadowView,
        depthClearValue: 1.0,
        depthLoadOp: 'clear',
        depthStoreOp: 'store',
      },
    });
    shadowPass.setBindGroup(0, this.shadowBindGroup);
    shadowPass.setPipeline(this.shadowTerrainPipeline);
    shadowPass.setVertexBuffer(0, this.terrainVertexBuffer);
    shadowPass.setIndexBuffer(this.terrainIndexBuffer, 'uint32');
    shadowPass.drawIndexed(this.terrainIndexCount);

    if (frame.instanceCount > 0 && this.instanceBuffer) {
      shadowPass.setPipeline(this.shadowInstancedPipeline);
      shadowPass.setVertexBuffer(1, this.instanceBuffer);
      for (const batch of frame.batches) {
        const mesh = this.meshes.get(batch.meshId);
        if (!mesh || batch.instanceCount === 0) {
          continue;
        }
        shadowPass.setVertexBuffer(0, mesh.vertexBuffer);
        shadowPass.setIndexBuffer(mesh.indexBuffer, 'uint32');
        shadowPass.drawIndexed(mesh.indexCount, batch.instanceCount, 0, 0, batch.firstInstance);
      }
    }
    shadowPass.end();

    const colorView = this.context.getCurrentTexture().createView();
    const mainPass = encoder.beginRenderPass({
      colorAttachments: [
        {
          view: colorView,
          clearValue: {
            r: frame.env.fogColor[0],
            g: frame.env.fogColor[1],
            b: frame.env.fogColor[2],
            a: 1.0,
          },
          loadOp: 'clear',
          storeOp: 'store',
        },
      ],
      depthStencilAttachment: {
        view: this.depthView,
        depthClearValue: 1.0,
        depthLoadOp: 'clear',
        depthStoreOp: 'store',
      },
    });

    mainPass.setPipeline(this.terrainPipeline);
    mainPass.setBindGroup(0, this.frameBindGroup);
    mainPass.setVertexBuffer(0, this.terrainVertexBuffer);
    mainPass.setIndexBuffer(this.terrainIndexBuffer, 'uint32');
    mainPass.drawIndexed(this.terrainIndexCount);

    if (frame.instanceCount > 0 && this.instanceBuffer) {
      mainPass.setPipeline(this.instancedPipeline);
      mainPass.setBindGroup(0, this.frameBindGroup);
      mainPass.setVertexBuffer(1, this.instanceBuffer);
      for (const batch of frame.batches) {
        const mesh = this.meshes.get(batch.meshId);
        if (!mesh || batch.instanceCount === 0) {
          continue;
        }
        mainPass.setVertexBuffer(0, mesh.vertexBuffer);
        mainPass.setIndexBuffer(mesh.indexBuffer, 'uint32');
        mainPass.drawIndexed(mesh.indexCount, batch.instanceCount, 0, 0, batch.firstInstance);
      }
    }

    mainPass.setPipeline(this.waterPipeline);
    mainPass.setBindGroup(0, this.waterBindGroup);
    mainPass.draw(6);

    if (frame.ghost) {
      const ghostMesh = this.meshes.get(frame.ghost.meshId);
      if (ghostMesh) {
        this.ghostF32[0] = frame.ghost.worldX;
        this.ghostF32[1] = frame.ghost.worldY;
        this.ghostF32[2] = frame.ghost.worldZ;
        this.ghostF32[3] = 0;
        this.ghostF32[4] = 1;
        this.ghostF32[5] = 1;
        this.ghostF32[6] = 1;
        this.ghostU32[7] = frame.ghost.valid ? 0x38ea73ff : 0xf24040ff;
        this.ghostU32[8] = frame.ghost.meshId;
        this.ghostU32[9] = 1;
        this.ghostU32[10] = 0;
        this.ghostU32[11] = frame.ghost.valid ? 8 : 16;
        this.device.queue.writeBuffer(this.ghostInstanceBuffer, 0, this.ghostData);

        mainPass.setPipeline(this.ghostPipeline);
        mainPass.setBindGroup(0, this.frameBindGroup);
        mainPass.setVertexBuffer(0, ghostMesh.vertexBuffer);
        mainPass.setIndexBuffer(ghostMesh.indexBuffer, 'uint32');
        mainPass.setVertexBuffer(1, this.ghostInstanceBuffer);
        mainPass.drawIndexed(ghostMesh.indexCount, 1, 0, 0, 0);
      }
    }

    mainPass.end();

    this.device.queue.submit([encoder.finish()]);
  }

  async pickAt(clientX: number, clientY: number): Promise<number> {
    if (!this.instanceBuffer || this.lastBatches.length === 0) {
      return 0;
    }

    const rect = this.canvas.getBoundingClientRect();
    if (rect.width <= 0 || rect.height <= 0) {
      return 0;
    }

    const px = Math.max(
      0,
      Math.min(this.canvas.width - 1, Math.floor(((clientX - rect.left) / rect.width) * this.canvas.width)),
    );
    const py = Math.max(
      0,
      Math.min(this.canvas.height - 1, Math.floor(((clientY - rect.top) / rect.height) * this.canvas.height)),
    );

    const encoder = this.device.createCommandEncoder();
    const pass = encoder.beginRenderPass({
      colorAttachments: [
        {
          view: this.pickingView,
          clearValue: { r: 0, g: 0, b: 0, a: 0 },
          loadOp: 'clear',
          storeOp: 'store',
        },
      ],
      depthStencilAttachment: {
        view: this.pickingDepthView,
        depthClearValue: 1.0,
        depthLoadOp: 'clear',
        depthStoreOp: 'store',
      },
    });

    pass.setScissorRect(px, py, 1, 1);
    pass.setPipeline(this.pickingPipeline);
    pass.setBindGroup(0, this.pickingBindGroup);
    pass.setVertexBuffer(1, this.instanceBuffer);
    for (const batch of this.lastBatches) {
      const mesh = this.meshes.get(batch.meshId);
      if (!mesh || batch.instanceCount === 0) {
        continue;
      }
      pass.setVertexBuffer(0, mesh.vertexBuffer);
      pass.setIndexBuffer(mesh.indexBuffer, 'uint32');
      pass.drawIndexed(mesh.indexCount, batch.instanceCount, 0, 0, batch.firstInstance);
    }
    pass.end();

    encoder.copyTextureToBuffer(
      { texture: this.pickingTexture, origin: { x: px, y: py, z: 0 } },
      { buffer: this.pickingReadback, bytesPerRow: 256 },
      { width: 1, height: 1, depthOrArrayLayers: 1 },
    );
    this.device.queue.submit([encoder.finish()]);

    await this.pickingReadback.mapAsync(GPUMapMode.READ);
    const view = new Uint32Array(this.pickingReadback.getMappedRange(0, 4));
    const picked = view[0] ?? 0;
    this.pickingReadback.unmap();
    return picked;
  }

  dispose(): void {
    this.terrainVertexBuffer?.destroy();
    this.terrainIndexBuffer?.destroy();
    this.instanceBuffer?.destroy();
    this.ghostInstanceBuffer?.destroy();
    this.frameUniformBuffer?.destroy();
    this.shadowUniformBuffer?.destroy();
    this.pickingReadback?.destroy();
    this.shadowTexture?.destroy();
    this.depthTexture?.destroy();
    this.pickingTexture?.destroy();
    this.pickingDepthTexture?.destroy();
    for (const mesh of this.meshes.values()) {
      mesh.vertexBuffer.destroy();
      mesh.indexBuffer.destroy();
    }
    this.meshes.clear();
  }

  private createStaticResources(catalog: IAssetCatalog): void {
    for (const id of catalog.getMeshIds()) {
      const geom = catalog.getMesh(id);
      const vertexBuffer = this.device.createBuffer({
        size: geom.vertices.byteLength,
        usage: GPUBufferUsage.VERTEX | GPUBufferUsage.COPY_DST,
      });
      this.device.queue.writeBuffer(
        vertexBuffer,
        0,
        geom.vertices.buffer,
        geom.vertices.byteOffset,
        geom.vertices.byteLength,
      );

      const indexBuffer = this.device.createBuffer({
        size: geom.indices.byteLength,
        usage: GPUBufferUsage.INDEX | GPUBufferUsage.COPY_DST,
      });
      this.device.queue.writeBuffer(
        indexBuffer,
        0,
        geom.indices.buffer,
        geom.indices.byteOffset,
        geom.indices.byteLength,
      );
      this.meshes.set(id, { vertexBuffer, indexBuffer, indexCount: geom.indices.length });
    }

    this.ghostInstanceBuffer = this.device.createBuffer({
      size: INSTANCE_STRIDE_BYTES,
      usage: GPUBufferUsage.VERTEX | GPUBufferUsage.COPY_DST,
    });

    this.shadowTexture = this.device.createTexture({
      size: { width: SHADOW_SIZE, height: SHADOW_SIZE },
      format: 'depth32float',
      usage: GPUTextureUsage.RENDER_ATTACHMENT | GPUTextureUsage.TEXTURE_BINDING,
    });
    this.shadowView = this.shadowTexture.createView();

    const shadowSampler = this.device.createSampler({
      compare: 'less',
      magFilter: 'linear',
      minFilter: 'linear',
    });

    this.frameUniformBuffer = this.device.createBuffer({
      size: FRAME_UNIFORM_BYTES,
      usage: GPUBufferUsage.UNIFORM | GPUBufferUsage.COPY_DST,
    });
    this.shadowUniformBuffer = this.device.createBuffer({
      size: 80,
      usage: GPUBufferUsage.UNIFORM | GPUBufferUsage.COPY_DST,
    });
    this.pickingReadback = this.device.createBuffer({
      size: 256,
      usage: GPUBufferUsage.COPY_DST | GPUBufferUsage.MAP_READ,
    });

    const frameBgl = this.device.createBindGroupLayout({
      entries: [
        { binding: 0, visibility: GPUShaderStage.VERTEX | GPUShaderStage.FRAGMENT, buffer: { type: 'uniform' } },
        { binding: 1, visibility: GPUShaderStage.FRAGMENT, texture: { sampleType: 'depth' } },
        { binding: 2, visibility: GPUShaderStage.FRAGMENT, sampler: { type: 'comparison' } },
      ],
    });
    const uniformOnlyBgl = this.device.createBindGroupLayout({
      entries: [
        { binding: 0, visibility: GPUShaderStage.VERTEX | GPUShaderStage.FRAGMENT, buffer: { type: 'uniform' } },
      ],
    });

    this.frameBindGroup = this.device.createBindGroup({
      layout: frameBgl,
      entries: [
        { binding: 0, resource: { buffer: this.frameUniformBuffer } },
        { binding: 1, resource: this.shadowView },
        { binding: 2, resource: shadowSampler },
      ],
    });
    this.shadowBindGroup = this.device.createBindGroup({
      layout: uniformOnlyBgl,
      entries: [{ binding: 0, resource: { buffer: this.shadowUniformBuffer } }],
    });
    this.waterBindGroup = this.device.createBindGroup({
      layout: uniformOnlyBgl,
      entries: [{ binding: 0, resource: { buffer: this.frameUniformBuffer } }],
    });
    this.pickingBindGroup = this.device.createBindGroup({
      layout: uniformOnlyBgl,
      entries: [{ binding: 0, resource: { buffer: this.frameUniformBuffer } }],
    });

    const terrainVertexLayout: GPUVertexBufferLayout = {
      arrayStride: 32,
      stepMode: 'vertex',
      attributes: [
        { shaderLocation: 0, offset: 0, format: 'float32x3' },
        { shaderLocation: 1, offset: 12, format: 'float32x3' },
        { shaderLocation: 2, offset: 24, format: 'uint32' },
        { shaderLocation: 3, offset: 28, format: 'uint32' },
      ],
    };

    const meshVertexLayout: GPUVertexBufferLayout = {
      arrayStride: 28,
      stepMode: 'vertex',
      attributes: [
        { shaderLocation: 0, offset: 0, format: 'float32x3' },
        { shaderLocation: 1, offset: 12, format: 'float32x3' },
        { shaderLocation: 2, offset: 24, format: 'float32' },
      ],
    };

    const instanceBufferLayout: GPUVertexBufferLayout = {
      arrayStride: INSTANCE_STRIDE_BYTES,
      stepMode: 'instance',
      attributes: [
        { shaderLocation: 3, offset: 0, format: 'float32x4' },
        { shaderLocation: 4, offset: 16, format: 'float32x4' },
        { shaderLocation: 5, offset: 32, format: 'uint32x4' },
      ],
    };

    const shadowModule = this.device.createShaderModule({ code: shadowWgsl });
    const shadowLayout = this.device.createPipelineLayout({ bindGroupLayouts: [uniformOnlyBgl] });
    this.shadowTerrainPipeline = this.device.createRenderPipeline({
      layout: shadowLayout,
      vertex: { module: shadowModule, entryPoint: 'vs_terrain', buffers: [terrainVertexLayout] },
      primitive: { topology: 'triangle-list', cullMode: 'back' },
      depthStencil: { format: 'depth32float', depthWriteEnabled: true, depthCompare: 'less' },
    });
    this.shadowInstancedPipeline = this.device.createRenderPipeline({
      layout: shadowLayout,
      vertex: { module: shadowModule, entryPoint: 'vs_instanced', buffers: [meshVertexLayout, instanceBufferLayout] },
      primitive: { topology: 'triangle-list', cullMode: 'back' },
      depthStencil: { format: 'depth32float', depthWriteEnabled: true, depthCompare: 'less' },
    });

    const frameLayout = this.device.createPipelineLayout({ bindGroupLayouts: [frameBgl] });
    const terrainModule = this.device.createShaderModule({ code: terrainWgsl });
    this.terrainPipeline = this.device.createRenderPipeline({
      layout: frameLayout,
      vertex: { module: terrainModule, entryPoint: 'vs_main', buffers: [terrainVertexLayout] },
      fragment: { module: terrainModule, entryPoint: 'fs_main', targets: [{ format: this.format }] },
      primitive: { topology: 'triangle-list', cullMode: 'back' },
      depthStencil: { format: 'depth24plus', depthWriteEnabled: true, depthCompare: 'less' },
    });

    const instModule = this.device.createShaderModule({ code: instancedWgsl });
    this.instancedPipeline = this.device.createRenderPipeline({
      layout: frameLayout,
      vertex: { module: instModule, entryPoint: 'vs_main', buffers: [meshVertexLayout, instanceBufferLayout] },
      fragment: { module: instModule, entryPoint: 'fs_main', targets: [{ format: this.format }] },
      primitive: { topology: 'triangle-list', cullMode: 'back' },
      depthStencil: { format: 'depth24plus', depthWriteEnabled: true, depthCompare: 'less' },
    });
    this.ghostPipeline = this.device.createRenderPipeline({
      layout: frameLayout,
      vertex: { module: instModule, entryPoint: 'vs_main', buffers: [meshVertexLayout, instanceBufferLayout] },
      fragment: {
        module: instModule,
        entryPoint: 'fs_main',
        targets: [
          {
            format: this.format,
            blend: {
              color: { srcFactor: 'src-alpha', dstFactor: 'one-minus-src-alpha', operation: 'add' },
              alpha: { srcFactor: 'one', dstFactor: 'one-minus-src-alpha', operation: 'add' },
            },
          },
        ],
      },
      primitive: { topology: 'triangle-list', cullMode: 'back' },
      depthStencil: { format: 'depth24plus', depthWriteEnabled: false, depthCompare: 'less-equal' },
    });

    const waterModule = this.device.createShaderModule({ code: waterWgsl });
    this.waterPipeline = this.device.createRenderPipeline({
      layout: shadowLayout,
      vertex: { module: waterModule, entryPoint: 'vs_main' },
      fragment: {
        module: waterModule,
        entryPoint: 'fs_main',
        targets: [
          {
            format: this.format,
            blend: {
              color: { srcFactor: 'src-alpha', dstFactor: 'one-minus-src-alpha', operation: 'add' },
              alpha: { srcFactor: 'one', dstFactor: 'one-minus-src-alpha', operation: 'add' },
            },
          },
        ],
      },
      primitive: { topology: 'triangle-list', cullMode: 'none' },
      depthStencil: { format: 'depth24plus', depthWriteEnabled: false, depthCompare: 'less' },
    });

    const pickModule = this.device.createShaderModule({ code: pickingWgsl });
    this.pickingPipeline = this.device.createRenderPipeline({
      layout: shadowLayout,
      vertex: { module: pickModule, entryPoint: 'vs_main', buffers: [meshVertexLayout, instanceBufferLayout] },
      fragment: { module: pickModule, entryPoint: 'fs_main', targets: [{ format: 'r32uint' }] },
      primitive: { topology: 'triangle-list', cullMode: 'back' },
      depthStencil: { format: 'depth24plus', depthWriteEnabled: true, depthCompare: 'less' },
    });
  }

  private createSizeDependentTextures(width: number, height: number): void {
    this.depthTexture?.destroy();
    this.pickingTexture?.destroy();
    this.pickingDepthTexture?.destroy();

    this.depthTexture = this.device.createTexture({
      size: { width, height },
      format: 'depth24plus',
      usage: GPUTextureUsage.RENDER_ATTACHMENT,
    });
    this.depthView = this.depthTexture.createView();

    this.pickingTexture = this.device.createTexture({
      size: { width, height },
      format: 'r32uint',
      usage: GPUTextureUsage.RENDER_ATTACHMENT | GPUTextureUsage.COPY_SRC,
    });
    this.pickingView = this.pickingTexture.createView();

    this.pickingDepthTexture = this.device.createTexture({
      size: { width, height },
      format: 'depth24plus',
      usage: GPUTextureUsage.RENDER_ATTACHMENT,
    });
    this.pickingDepthView = this.pickingDepthTexture.createView();
  }

  private ensureInstanceCapacity(requiredBytes: number): void {
    if (this.instanceBuffer && requiredBytes <= this.instanceCapacityBytes) {
      return;
    }
    this.instanceBuffer?.destroy();
    let cap = Math.max(4096, this.instanceCapacityBytes);
    while (cap < requiredBytes) {
      cap *= 2;
    }
    this.instanceCapacityBytes = cap;
    this.instanceBuffer = this.device.createBuffer({
      size: cap,
      usage: GPUBufferUsage.VERTEX | GPUBufferUsage.COPY_DST,
    });
  }

  private updateUniforms(frame: RenderFrameInputs): void {
    const target = vec3.fromValues(frame.targetPos[0], frame.targetPos[1], frame.targetPos[2]);
    const sunEye = vec3.fromValues(
      target[0] + frame.env.sunDir[0] * 120,
      target[1] + frame.env.sunDir[1] * 120,
      target[2] + frame.env.sunDir[2] * 120,
    );
    mat4.lookAt(this.lightView, sunEye, target, [0, 1, 0]);
    mat4.ortho(this.lightProj, -85, 85, -85, 85, 1, 260);
    mat4.multiply(this.lightViewProj, this.lightProj, this.lightView);

    this.uniformF32.set(frame.viewProj, 0);
    this.uniformF32.set(this.lightViewProj, 16);
    this.uniformF32[32] = frame.cameraPos[0];
    this.uniformF32[33] = frame.cameraPos[1];
    this.uniformF32[34] = frame.cameraPos[2];
    this.uniformF32[35] = 1.0;
    new Uint8Array(this.uniformData, 36 * 4, frame.envBytes.byteLength).set(frame.envBytes);
    this.device.queue.writeBuffer(this.frameUniformBuffer, 0, this.uniformData);

    this.shadowUniformData.set(this.lightViewProj, 0);
    this.shadowUniformData[16] = frame.env.elapsedTime;
    this.device.queue.writeBuffer(this.shadowUniformBuffer, 0, this.shadowUniformData);
  }
}
