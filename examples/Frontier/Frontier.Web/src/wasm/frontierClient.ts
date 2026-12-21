import type {
  BuildingCatalogEntry,
  EnvironmentStateView,
  HudSnapshot,
  MeshBatchView,
  PlacementValidation,
  TelemetrySnapshot,
} from '../render/types';

export const INSTANCE_STRIDE_BYTES = 48;
export const INSTANCE_STRIDE_FLOATS = 12;
export const TERRAIN_VERTEX_BYTES = 32;
export const ENV_STATE_BYTES = 80;

export function readEnvironmentState(f32: Float32Array, u32: Uint32Array, byteAddress: number): EnvironmentStateView {
  const o = byteAddress >>> 2;
  return {
    timeOfDay: f32[o] ?? 0,
    elapsedTime: f32[o + 1] ?? 0,
    waterLevel: f32[o + 2] ?? 0,
    fogDensity: f32[o + 3] ?? 0,
    sunDir: [f32[o + 4] ?? 0, f32[o + 5] ?? 1, f32[o + 6] ?? 0],
    sunIntensity: f32[o + 7] ?? 1,
    sunColor: [f32[o + 8] ?? 1, f32[o + 9] ?? 1, f32[o + 10] ?? 1],
    ambientIntensity: f32[o + 11] ?? 0.3,
    ambientColor: [f32[o + 12] ?? 0.4, f32[o + 13] ?? 0.5, f32[o + 14] ?? 0.6],
    weatherKind: u32[o + 15] ?? 0,
    fogColor: [f32[o + 16] ?? 0.5, f32[o + 17] ?? 0.6, f32[o + 18] ?? 0.7],
    selectedPickingId: u32[o + 19] ?? 0,
  };
}

interface WasmBridgeExports {
  Initialize(seed: number): void;
  Step(dt: number): void;
  SetTimeControl(paused: boolean, speedMultiplier: number): void;
  RegenerateIsland(seed: number): void;
  SelectByPickingId(pickingId: number): void;
  GetTerrainRevision(): number;
  GetTerrainVertexCount(): number;
  GetTerrainIndexCount(): number;
  GetInstanceCount(): number;
  GetBatchCount(): number;
  GetTerrainVertexAddress(): number;
  GetTerrainIndexAddress(): number;
  GetInstanceBufferAddress(): number;
  GetBatchBufferAddress(): number;
  GetEnvironmentStateAddress(): number;
  GetHudSnapshotJson(): string;
  GetTelemetryJson(): string;
  GetBuildingCatalogJson(): string;
  ValidatePlacementJson(kind: number, gx: number, gz: number): string;
  PlaceBuilding(kind: number, gx: number, gz: number): boolean;
  UpgradeSelectedBuilding(): boolean;
  DemolishSelectedBuilding(): boolean;
  ExportSaveBytes(): Uint8Array;
  ImportSaveBytes(data: Uint8Array): string;
  Shutdown(): void;
}

interface DotnetRuntimeHandle {
  getAssemblyExports(name: string): Promise<{ Frontier: { Wasm: { FrontierBridge: WasmBridgeExports } } }>;
  getConfig(): { mainAssemblyName: string };
  localHeapViewF32(): Float32Array;
  localHeapViewU32(): Uint32Array;
  localHeapViewU8(): Uint8Array;
}

export class FrontierClient {
  private readonly bridge: WasmBridgeExports;
  private readonly runtime: DotnetRuntimeHandle;
  private lastTerrainRevision = -1;

  private constructor(runtime: DotnetRuntimeHandle, bridge: WasmBridgeExports) {
    this.runtime = runtime;
    this.bridge = bridge;
  }

  static async create(frameworkBaseUrl: string, initialSeed = 42): Promise<FrontierClient> {
    const relativePath = `${frameworkBaseUrl.replace(/\/$/, '')}/dotnet.js`;
    const dotnetUrl = typeof window !== 'undefined' ? new URL(relativePath, window.location.href).href : relativePath;
    const mod = (await import(/* @vite-ignore */ dotnetUrl)) as {
      dotnet: { create(): Promise<DotnetRuntimeHandle> };
    };
    const runtime = await mod.dotnet.create();
    const config = runtime.getConfig();
    const exports = await runtime.getAssemblyExports(config.mainAssemblyName);
    const bridge = exports.Frontier.Wasm.FrontierBridge;
    bridge.Initialize(initialSeed);
    return new FrontierClient(runtime, bridge);
  }

  step(dt: number): void {
    this.bridge.Step(dt);
  }

  setTimeControl(paused: boolean, speedMultiplier: number): void {
    this.bridge.SetTimeControl(paused, speedMultiplier);
  }

  regenerateIsland(seed: number): void {
    this.bridge.RegenerateIsland(seed);
  }

  selectByPickingId(pickingId: number): void {
    this.bridge.SelectByPickingId(pickingId);
  }

  consumeTerrainIfDirty(): { vertices: Uint8Array; indices: Uint8Array; indexCount: number } | null {
    const rev = this.bridge.GetTerrainRevision();
    if (rev === this.lastTerrainRevision) {
      return null;
    }

    this.lastTerrainRevision = rev;
    const vCount = this.bridge.GetTerrainVertexCount();
    const iCount = this.bridge.GetTerrainIndexCount();
    const vAddr = this.bridge.GetTerrainVertexAddress();
    const iAddr = this.bridge.GetTerrainIndexAddress();
    const u8 = this.runtime.localHeapViewU8();

    return {
      vertices: u8.subarray(vAddr, vAddr + vCount * TERRAIN_VERTEX_BYTES),
      indices: u8.subarray(iAddr, iAddr + iCount * 4),
      indexCount: iCount,
    };
  }

  readFrameBuffers(): {
    env: EnvironmentStateView;
    envBytes: Uint8Array;
    instanceBytes: Uint8Array;
    instanceCount: number;
    batches: MeshBatchView[];
  } {
    const f32 = this.runtime.localHeapViewF32();
    const u32 = this.runtime.localHeapViewU32();
    const u8 = this.runtime.localHeapViewU8();

    const envAddr = this.bridge.GetEnvironmentStateAddress();
    const env = readEnvironmentState(f32, u32, envAddr);
    const envBytes = u8.subarray(envAddr, envAddr + ENV_STATE_BYTES);

    const instanceCount = this.bridge.GetInstanceCount();
    const instanceAddr = this.bridge.GetInstanceBufferAddress();
    const instanceBytes =
      instanceCount > 0 && instanceAddr !== 0
        ? u8.subarray(instanceAddr, instanceAddr + instanceCount * INSTANCE_STRIDE_BYTES)
        : new Uint8Array(0);

    const batchCount = this.bridge.GetBatchCount();
    const batchAddr = this.bridge.GetBatchBufferAddress();
    const batches: MeshBatchView[] = [];
    if (batchCount > 0 && batchAddr !== 0) {
      const base = batchAddr >>> 2;
      for (let i = 0; i < batchCount; i++) {
        const slot = base + i * 4;
        batches.push({
          meshId: u32[slot] ?? 0,
          firstInstance: u32[slot + 1] ?? 0,
          instanceCount: u32[slot + 2] ?? 0,
        });
      }
    }

    return { env, envBytes, instanceBytes, instanceCount, batches };
  }

  getHudSnapshot(): HudSnapshot {
    return JSON.parse(this.bridge.GetHudSnapshotJson()) as HudSnapshot;
  }

  getTelemetrySnapshot(): TelemetrySnapshot {
    return JSON.parse(this.bridge.GetTelemetryJson()) as TelemetrySnapshot;
  }

  getBuildingCatalog(): BuildingCatalogEntry[] {
    return JSON.parse(this.bridge.GetBuildingCatalogJson()) as BuildingCatalogEntry[];
  }

  validatePlacement(kind: number, gx: number, gz: number): PlacementValidation {
    return JSON.parse(this.bridge.ValidatePlacementJson(kind, gx, gz)) as PlacementValidation;
  }

  placeBuilding(kind: number, gx: number, gz: number): boolean {
    return this.bridge.PlaceBuilding(kind, gx, gz);
  }

  upgradeSelectedBuilding(): boolean {
    return this.bridge.UpgradeSelectedBuilding();
  }

  demolishSelectedBuilding(): boolean {
    return this.bridge.DemolishSelectedBuilding();
  }

  exportSaveBytes(): Uint8Array {
    return Uint8Array.from(this.bridge.ExportSaveBytes());
  }

  importSaveBytes(bytes: Uint8Array): string {
    return this.bridge.ImportSaveBytes(Uint8Array.from(bytes));
  }

  dispose(): void {
    this.bridge.Shutdown();
  }
}
