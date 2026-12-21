import './styles/main.css';
import { IsometricCamera } from './render/camera';
import { ProceduralAssetCatalog } from './render/proceduralMeshes';
import { TerrainHeightField } from './render/terrainRaycast';
import type { BuildingCatalogEntry, GhostPreviewInput, PlacementValidation } from './render/types';
import { WebGpuBackend } from './render/webgpuBackend';
import { AUTOSAVE_SLOT_ID, SaveStore } from './storage/saveStore';
import { DebugOverlayController } from './ui/debugOverlay';
import { HudController } from './ui/hud';
import { SaveModalController } from './ui/saveModal';
import { FrontierClient } from './wasm/frontierClient';

const canvas = document.getElementById('viewport') as HTMLCanvasElement;
const errorBanner = document.getElementById('error-banner')!;
const toastBanner = document.getElementById('toast-banner')!;

let toastTimer: number | null = null;

function showError(message: string): void {
  errorBanner.textContent = message;
  errorBanner.classList.remove('hidden');
}

function showToast(message: string): void {
  toastBanner.textContent = message;
  toastBanner.classList.remove('hidden');
  if (toastTimer !== null) {
    window.clearTimeout(toastTimer);
  }
  toastTimer = window.setTimeout(() => {
    toastBanner.classList.add('hidden');
  }, 2600);
}

function resolveLv1MeshId(kind: number): number {
  return 8 + (kind - 1) * 3;
}

async function bootstrap(): Promise<void> {
  const client = await FrontierClient.create(`${import.meta.env.BASE_URL}_framework`, 42);
  const catalogEntries: BuildingCatalogEntry[] = client.getBuildingCatalog();
  const backend = new WebGpuBackend();
  const catalog = new ProceduralAssetCatalog();
  const camera = new IsometricCamera();
  const overlay = new DebugOverlayController();
  const saveStore = new SaveStore();

  backend.onDeviceLost((info) => {
    showError(`WebGPU device lost (${info.reason}): ${info.message}`);
  });

  await backend.initialize(canvas, catalog);

  let paused = false;
  let speed = 1;
  let seed = 42;
  let autosaveEnabled = true;
  let autosaveElapsed = 0;

  let terrainField: TerrainHeightField | null = null;
  let activeBuildKind: number | null = null;
  let pointerNdcX = 0;
  let pointerNdcY = 0;
  let pointerInside = false;
  let cachedCellKey = '';
  let cachedValidation: (PlacementValidation & { gx: number; gz: number }) | null = null;
  let lastViewProj: Float32Array = new Float32Array(16);

  const setActiveBuildKind = (kind: number | null): void => {
    activeBuildKind = kind;
    cachedCellKey = '';
    cachedValidation = null;
    hud.setActiveBuildKind(kind);
    if (kind !== null) {
      const def = catalogEntries.find((e) => e.kind === kind);
      hud.setBuildHint(
        def ? `Placing ${def.name} (Click to place · Shift+Click multi · Esc/Right-Click cancel)` : null,
      );
    } else {
      hud.setBuildHint(null);
    }
  };

  const handleImportSave = (bytes: Uint8Array): string => {
    const err = client.importSaveBytes(bytes);
    if (!err) {
      const snap = client.getHudSnapshot();
      seed = snap.seed;
      paused = snap.paused;
      speed = snap.speed;
      setActiveBuildKind(null);
      showToast(`Loaded colony (Day ${snap.day}, Seed ${snap.seed})`);
    }
    return err;
  };

  const saveModal = new SaveModalController(saveStore, {
    onExportCurrent: () => client.exportSaveBytes(),
    onImportBytes: handleImportSave,
    onAutosaveToggle: (enabled) => {
      autosaveEnabled = enabled;
    },
  });

  const hud = new HudController(catalogEntries, {
    onTogglePause: () => {
      paused = !paused;
      client.setTimeControl(paused, speed);
    },
    onSetSpeed: (nextSpeed) => {
      paused = false;
      speed = nextSpeed;
      client.setTimeControl(false, speed);
    },
    onNewSeed: () => {
      seed = (seed + 101) >>> 0;
      client.regenerateIsland(seed);
      setActiveBuildKind(null);
    },
    onOpenSaves: () => {
      saveModal.open();
    },
    onSelectBuildKind: setActiveBuildKind,
    onUpgradeSelected: () => {
      if (client.upgradeSelectedBuilding()) {
        showToast('Upgrade started');
      }
    },
    onDemolishSelected: () => {
      if (client.demolishSelectedBuilding()) {
        showToast('Building demolished (50% refunded)');
      }
    },
  });

  const quickSave = (): void => {
    try {
      const bytes = client.exportSaveBytes();
      void saveStore
        .saveSlot('quicksave', 'Quick Save', bytes)
        .then(() => showToast('Colony quick-saved'))
        .catch((err: unknown) => showToast(err instanceof Error ? err.message : String(err)));
    } catch (err: unknown) {
      showToast(err instanceof Error ? err.message : String(err));
    }
  };

  const keys = new Set<string>();
  window.addEventListener('keydown', (e) => {
    if (e.code === 'F3') {
      e.preventDefault();
      overlay.toggle();
      return;
    }
    if (e.code === 'Escape') {
      if (saveModal.isOpen) {
        saveModal.close();
        return;
      }
      if (activeBuildKind !== null) {
        setActiveBuildKind(null);
        return;
      }
    }
    if (document.activeElement?.tagName === 'INPUT') {
      return;
    }
    if ((e.ctrlKey || e.metaKey) && e.code === 'KeyS') {
      e.preventDefault();
      quickSave();
      return;
    }
    if (!e.ctrlKey && !e.metaKey && e.code.startsWith('Digit')) {
      const idx = Number(e.code.slice(5)) - 1;
      const entry = catalogEntries[idx];
      if (entry) {
        setActiveBuildKind(activeBuildKind === entry.kind ? null : entry.kind);
        return;
      }
    }
    keys.add(e.code);
  });
  window.addEventListener('keyup', (e) => {
    keys.delete(e.code);
  });

  let dragButton = -1;
  let downX = 0;
  let downY = 0;
  let lastX = 0;
  let lastY = 0;

  canvas.addEventListener('contextmenu', (e) => e.preventDefault());
  canvas.addEventListener('pointerleave', () => {
    pointerInside = false;
  });
  canvas.addEventListener('pointerdown', (e) => {
    if (e.button === 2 && activeBuildKind !== null) {
      setActiveBuildKind(null);
      return;
    }
    dragButton = e.button;
    downX = e.clientX;
    downY = e.clientY;
    lastX = e.clientX;
    lastY = e.clientY;
  });
  window.addEventListener('pointermove', (e) => {
    const rect = canvas.getBoundingClientRect();
    if (rect.width > 0 && rect.height > 0) {
      pointerNdcX = ((e.clientX - rect.left) / rect.width) * 2 - 1;
      pointerNdcY = 1 - ((e.clientY - rect.top) / rect.height) * 2;
      pointerInside =
        e.clientX >= rect.left && e.clientX <= rect.right && e.clientY >= rect.top && e.clientY <= rect.bottom;
    }
    if (dragButton < 0) {
      return;
    }
    const dx = e.clientX - lastX;
    const dy = e.clientY - lastY;
    lastX = e.clientX;
    lastY = e.clientY;
    if (dragButton === 2) {
      camera.pan(-dx * 0.08, dy * 0.08);
    } else if (dragButton === 1) {
      camera.rotate(dx * 0.008);
    }
  });
  window.addEventListener('pointerup', (e) => {
    const isClick = dragButton === 0 && Math.hypot(e.clientX - downX, e.clientY - downY) < 5;
    dragButton = -1;
    if (!isClick) {
      return;
    }

    if (activeBuildKind !== null && cachedValidation) {
      if (cachedValidation.valid && client.placeBuilding(activeBuildKind, cachedValidation.gx, cachedValidation.gz)) {
        cachedCellKey = '';
        cachedValidation = null;
        showToast('Construction site placed');
        if (!e.shiftKey) {
          setActiveBuildKind(null);
        }
      } else {
        showToast(cachedValidation.reason || 'Cannot build here');
      }
      return;
    }

    void backend.pickAt(e.clientX, e.clientY).then((id) => {
      client.selectByPickingId(id);
    });
  });
  canvas.addEventListener(
    'wheel',
    (e) => {
      e.preventDefault();
      camera.zoomBy(e.deltaY * 0.04);
    },
    { passive: false },
  );

  let lastNow = performance.now();
  let uiTick = 0;

  function resolveGhost(): GhostPreviewInput | null {
    if (activeBuildKind === null || !pointerInside || !terrainField) {
      return null;
    }

    const hit = terrainField.raycastNdc(pointerNdcX, pointerNdcY, lastViewProj);
    if (!hit) {
      return null;
    }

    const key = `${activeBuildKind}:${hit.gx},${hit.gz}`;
    if (key !== cachedCellKey) {
      cachedCellKey = key;
      const val = client.validatePlacement(activeBuildKind, hit.gx, hit.gz);
      cachedValidation = { ...val, gx: hit.gx, gz: hit.gz };
      const def = catalogEntries.find((entry) => entry.kind === activeBuildKind);
      hud.setBuildHint(`${def?.name ?? 'Building'} (${hit.gx},${hit.gz}) — ${val.reason}`);
    }

    if (!cachedValidation) {
      return null;
    }
    return {
      meshId: resolveLv1MeshId(activeBuildKind),
      worldX: cachedValidation.worldX,
      worldY: cachedValidation.worldY,
      worldZ: cachedValidation.worldZ,
      valid: cachedValidation.valid,
    };
  }

  function frame(now: number): void {
    const dt = Math.min(0.1, (now - lastNow) / 1000);
    lastNow = now;

    if (!saveModal.isOpen) {
      const panSpeed = 28 * dt;
      const panX =
        (keys.has('KeyD') || keys.has('ArrowRight') ? 1 : 0) - (keys.has('KeyA') || keys.has('ArrowLeft') ? 1 : 0);
      const panY =
        (keys.has('KeyW') || keys.has('ArrowUp') ? 1 : 0) - (keys.has('KeyS') || keys.has('ArrowDown') ? 1 : 0);
      if (panX !== 0 || panY !== 0) {
        camera.pan(panX * panSpeed, panY * panSpeed);
      }
      if (keys.has('KeyQ')) {
        camera.rotate(-1.5 * dt);
      }
      if (keys.has('KeyE')) {
        camera.rotate(1.5 * dt);
      }
    }

    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    backend.resize(canvas.clientWidth * dpr, canvas.clientHeight * dpr);

    client.step(dt);
    if (autosaveEnabled && !paused) {
      autosaveElapsed += dt;
      if (autosaveElapsed >= 60) {
        autosaveElapsed = 0;
        const bytes = client.exportSaveBytes();
        void saveStore.saveSlot(AUTOSAVE_SLOT_ID, 'Auto-Save', bytes).catch(() => undefined);
      }
    }

    const terrain = client.consumeTerrainIfDirty();
    if (terrain) {
      backend.uploadTerrain(terrain.vertices, terrain.indices, terrain.indexCount);
      terrainField = TerrainHeightField.fromVertexBytes(terrain.vertices);
    }

    const buffers = client.readFrameBuffers();
    const { viewProj, cameraPos, targetPos } = camera.computeMatrices(canvas.width / Math.max(1, canvas.height));
    lastViewProj = viewProj;
    const ghost = resolveGhost();

    const rStart = performance.now();
    backend.renderFrame({
      env: buffers.env,
      envBytes: buffers.envBytes,
      instanceBytes: buffers.instanceBytes,
      instanceCount: buffers.instanceCount,
      batches: buffers.batches,
      viewProj,
      cameraPos,
      targetPos,
      ghost,
    });
    const renderMs = performance.now() - rStart;
    const frameMs = performance.now() - now;

    if (uiTick++ % 6 === 0) {
      hud.update(client.getHudSnapshot());
      if (overlay.isVisible) {
        overlay.update(client.getTelemetrySnapshot(), backend.name, renderMs, frameMs);
      }
    }

    requestAnimationFrame(frame);
  }

  requestAnimationFrame(frame);
}

bootstrap().catch((err: unknown) => {
  const message = err instanceof Error ? err.message : String(err);
  showError(`Failed to start Frontier: ${message}`);
});
