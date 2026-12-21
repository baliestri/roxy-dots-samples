import './styles/main.css';
import { IsometricCamera } from './render/camera';
import { ProceduralAssetCatalog } from './render/proceduralMeshes';
import { WebGpuBackend } from './render/webgpuBackend';
import { DebugOverlayController } from './ui/debugOverlay';
import { HudController } from './ui/hud';
import { FrontierClient } from './wasm/frontierClient';

const canvas = document.getElementById('viewport') as HTMLCanvasElement;
const errorBanner = document.getElementById('error-banner')!;

function showError(message: string): void {
  errorBanner.textContent = message;
  errorBanner.classList.remove('hidden');
}

async function bootstrap(): Promise<void> {
  const client = await FrontierClient.create(`${import.meta.env.BASE_URL}_framework`, 42);
  const backend = new WebGpuBackend();
  const catalog = new ProceduralAssetCatalog();
  const camera = new IsometricCamera();
  const overlay = new DebugOverlayController();

  backend.onDeviceLost((info) => {
    showError(`WebGPU device lost (${info.reason}): ${info.message}`);
  });

  await backend.initialize(canvas, catalog);

  let paused = false;
  let speed = 1;
  let seed = 42;

  const hud = new HudController(
    () => {
      paused = !paused;
      client.setTimeControl(paused, speed);
    },
    (nextSpeed) => {
      paused = false;
      speed = nextSpeed;
      client.setTimeControl(false, speed);
    },
    () => {
      seed = (seed + 101) >>> 0;
      client.regenerateIsland(seed);
    },
  );

  const keys = new Set<string>();
  window.addEventListener('keydown', (e) => {
    if (e.code === 'F3') {
      e.preventDefault();
      overlay.toggle();
      return;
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
  canvas.addEventListener('pointerdown', (e) => {
    dragButton = e.button;
    downX = e.clientX;
    downY = e.clientY;
    lastX = e.clientX;
    lastY = e.clientY;
  });
  window.addEventListener('pointermove', (e) => {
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
    if (dragButton === 0 && Math.hypot(e.clientX - downX, e.clientY - downY) < 5) {
      void backend.pickAt(e.clientX, e.clientY).then((id) => {
        client.selectByPickingId(id);
      });
    }
    dragButton = -1;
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

  function frame(now: number): void {
    const dt = Math.min(0.1, (now - lastNow) / 1000);
    lastNow = now;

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

    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    backend.resize(canvas.clientWidth * dpr, canvas.clientHeight * dpr);

    client.step(dt);
    const terrain = client.consumeTerrainIfDirty();
    if (terrain) {
      backend.uploadTerrain(terrain.vertices, terrain.indices, terrain.indexCount);
    }

    const buffers = client.readFrameBuffers();
    const { viewProj, cameraPos, targetPos } = camera.computeMatrices(canvas.width / Math.max(1, canvas.height));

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
