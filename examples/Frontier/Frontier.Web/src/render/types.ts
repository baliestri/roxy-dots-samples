export interface MeshGeometry {
  readonly vertices: Float32Array;
  readonly indices: Uint32Array;
}

export interface IAssetCatalog {
  getMesh(meshId: number): MeshGeometry;
  getMeshIds(): readonly number[];
}

export interface GhostPreviewInput {
  readonly meshId: number;
  readonly worldX: number;
  readonly worldY: number;
  readonly worldZ: number;
  readonly valid: boolean;
}

export interface MeshBatchView {
  readonly meshId: number;
  readonly firstInstance: number;
  readonly instanceCount: number;
}

export interface EnvironmentStateView {
  readonly timeOfDay: number;
  readonly elapsedTime: number;
  readonly waterLevel: number;
  readonly fogDensity: number;
  readonly sunDir: readonly [number, number, number];
  readonly sunIntensity: number;
  readonly sunColor: readonly [number, number, number];
  readonly ambientIntensity: number;
  readonly ambientColor: readonly [number, number, number];
  readonly weatherKind: number;
  readonly fogColor: readonly [number, number, number];
  readonly selectedPickingId: number;
}

export interface ResourceBundleDto {
  readonly wood: number;
  readonly stone: number;
  readonly food: number;
  readonly planks: number;
  readonly cutStone: number;
  readonly rations: number;
}

export interface BuildingTierDto {
  readonly level: number;
  readonly workSeconds: number;
  readonly cost: ResourceBundleDto;
}

export interface BuildingCatalogEntry {
  readonly kind: number;
  readonly name: string;
  readonly summary: string;
  readonly halfExtentCells: number;
  readonly tiers: readonly BuildingTierDto[];
}

export interface PlacementValidation {
  readonly valid: boolean;
  readonly reason: string;
  readonly worldX: number;
  readonly worldY: number;
  readonly worldZ: number;
}

export interface SelectedEntityInfo {
  readonly kind: string;
  readonly title: string;
  readonly subtitle: string;
  readonly detail: string;
  readonly buildingKind?: number;
  readonly level?: number;
  readonly maxLevel?: number;
  readonly phase?: string;
  readonly canUpgrade?: boolean;
  readonly upgradeBlockedReason?: string;
  readonly upgradeCost?: ResourceBundleDto | null;
  readonly canDemolish?: boolean;
}

export interface HudSnapshot {
  readonly seed: number;
  readonly terrainRevision: number;
  readonly wood: number;
  readonly stone: number;
  readonly food: number;
  readonly planks: number;
  readonly cutStone: number;
  readonly rations: number;
  readonly storageCap: number;
  readonly populationCap: number;
  readonly marketBonusPct: number;
  readonly colonists: number;
  readonly buildings: number;
  readonly day: number;
  readonly timeOfDay: number;
  readonly paused: boolean;
  readonly speed: number;
  readonly weather: string;
  readonly temperatureC: number;
  readonly selected: SelectedEntityInfo | null;
}

export interface TelemetrySnapshot {
  readonly entityCount: number;
  readonly archetypeCount: number;
  readonly chunkCount: number;
  readonly activePayloadBytes: number;
  readonly peakPayloadBytes: number;
  readonly queryPlanCount: number;
  readonly commandsRecorded: number;
  readonly commandsExecuted: number;
  readonly pendingCommands: number;
  readonly resourceCount: number;
  readonly resourceBytes: number;
  readonly workers: number;
  readonly multithreadingSupported: boolean;
  readonly simMs: number;
  readonly extractMs: number;
  readonly instanceCount: number;
  readonly drawBatches: number;
  readonly terrainRevision: number;
}

export interface RenderFrameInputs {
  readonly env: EnvironmentStateView;
  readonly envBytes: Uint8Array;
  readonly instanceBytes: Uint8Array;
  readonly instanceCount: number;
  readonly batches: readonly MeshBatchView[];
  readonly viewProj: Float32Array;
  readonly cameraPos: readonly [number, number, number];
  readonly targetPos: readonly [number, number, number];
  readonly ghost?: GhostPreviewInput | null;
}

export interface IRenderBackend {
  readonly name: string;
  initialize(canvas: HTMLCanvasElement, catalog: IAssetCatalog): Promise<void>;
  uploadTerrain(vertices: Uint8Array, indices: Uint8Array, indexCount: number): void;
  renderFrame(frame: RenderFrameInputs): void;
  pickAt(clientX: number, clientY: number): Promise<number>;
  resize(width: number, height: number): void;
  dispose(): void;
}
