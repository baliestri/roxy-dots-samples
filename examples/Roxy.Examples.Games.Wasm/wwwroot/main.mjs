import { dotnet } from './_framework/dotnet.js';

const isBrowser = typeof window !== 'undefined' && typeof document !== 'undefined';

const { getAssemblyExports, getConfig, runMain, exit, localHeapViewI32, localHeapViewF32, localHeapViewU32 } = await dotnet.create();
const config = getConfig();
const exports = await getAssemblyExports(config.mainAssemblyName);
const bridge = exports.Roxy.Examples.Games.Wasm.GameBridge;

if (!isBrowser) {
  bridge.Initialize();
  const catalog = JSON.parse(bridge.GetCatalogJson());
  for (const item of catalog) {
    if (!bridge.SelectGame(item.id)) {
      throw new Error(`Failed to select ${item.id}`);
    }
    bridge.Step(1 / 60, 0.5, -0.5, true, false, 240, 180, true, true, false, 0);
    const count = bridge.GetRenderCommandCount();
    const addr = bridge.GetRenderBufferAddress();
    if (count <= 0 || addr === 0) {
      throw new Error(`Empty render buffer for ${item.id}`);
    }
    const i32 = localHeapViewI32();
    const firstKind = i32[addr >>> 2];
    if (firstKind < 0 || firstKind > 6) {
      throw new Error(`Unexpected render primitive kind ${firstKind} for ${item.id}`);
    }
  }
  bridge.Shutdown();

  const code = await runMain(config.mainAssemblyName, ['--smoke']);
  exit(code);
} else {
  const { createCanvasRenderer } = await import('./renderer.mjs');

  bridge.Initialize();
  const catalog = JSON.parse(bridge.GetCatalogJson());

  const canvas = document.getElementById('arena');
  const drawCommands = createCanvasRenderer(canvas);

  const tabsEl = document.getElementById('game-tabs');
  const actionsEl = document.getElementById('action-buttons');
  const pauseBtn = document.getElementById('btn-pause');
  const resetBtn = document.getElementById('btn-reset');
  const statusPill = document.getElementById('status-pill');

  const keysDown = new Set();
  const pointer = {
    x: 480,
    y: 270,
    down: false,
    justPressed: false,
    justReleased: false,
  };
  let primaryEdge = false;
  let secondaryEdge = false;
  let paused = false;

  function toLogicalCoords(clientX, clientY) {
    const rect = canvas.getBoundingClientRect();
    if (rect.width <= 0 || rect.height <= 0) {
      return { x: 480, y: 270 };
    }
    return {
      x: ((clientX - rect.left) / rect.width) * 960,
      y: ((clientY - rect.top) / rect.height) * 540,
    };
  }

  canvas.addEventListener('pointerdown', (e) => {
    canvas.setPointerCapture(e.pointerId);
    const p = toLogicalCoords(e.clientX, e.clientY);
    pointer.x = p.x;
    pointer.y = p.y;
    pointer.down = true;
    pointer.justPressed = true;
    if (e.button === 2) {
      secondaryEdge = true;
    }
  });

  canvas.addEventListener('pointermove', (e) => {
    const p = toLogicalCoords(e.clientX, e.clientY);
    pointer.x = p.x;
    pointer.y = p.y;
  });

  canvas.addEventListener('pointerup', (e) => {
    const p = toLogicalCoords(e.clientX, e.clientY);
    pointer.x = p.x;
    pointer.y = p.y;
    pointer.down = false;
    pointer.justReleased = true;
  });

  canvas.addEventListener('contextmenu', (e) => e.preventDefault());

  window.addEventListener('keydown', (e) => {
    keysDown.add(e.code);
    if (e.code === 'Space') {
      primaryEdge = true;
      e.preventDefault();
    } else if (e.code === 'KeyQ') {
      bridge.TriggerAction(1, 0);
    } else if (e.code === 'KeyE') {
      bridge.TriggerAction(2, 0);
    } else if (e.code === 'KeyR') {
      bridge.TriggerAction(3, 0);
    }
  });

  window.addEventListener('keyup', (e) => {
    keysDown.delete(e.code);
  });

  function renderGameMetadata(meta) {
    document.getElementById('game-title').textContent = meta.title;
    document.getElementById('game-genre').textContent = meta.genre;
    document.getElementById('game-summary').textContent = meta.summary;
    document.getElementById('controls-hint').textContent = meta.controlsHint;

    for (const btn of tabsEl.querySelectorAll('.tab')) {
      btn.classList.toggle('active', btn.dataset.id === meta.id);
    }

    actionsEl.innerHTML = '';
    for (const act of meta.actions) {
      const button = document.createElement('button');
      button.type = 'button';
      button.className = 'btn';
      button.textContent = act.label;
      button.addEventListener('click', () => bridge.TriggerAction(act.action, act.argument));
      actionsEl.appendChild(button);
    }

    const badgesEl = document.getElementById('feature-badges');
    badgesEl.innerHTML = '';
    for (const badge of meta.featureBadges) {
      const span = document.createElement('span');
      span.className = 'badge';
      span.textContent = badge;
      badgesEl.appendChild(span);
    }
  }

  for (const item of catalog) {
    const tab = document.createElement('button');
    tab.type = 'button';
    tab.className = 'tab';
    tab.dataset.id = item.id;
    tab.textContent = item.title;
    tab.addEventListener('click', () => {
      if (bridge.SelectGame(item.id)) {
        paused = false;
        pauseBtn.textContent = 'Pause';
        renderGameMetadata(item);
      }
    });
    tabsEl.appendChild(tab);
  }

  if (catalog.length > 0) {
    renderGameMetadata(catalog[0]);
  }

  pauseBtn.addEventListener('click', () => {
    paused = !paused;
    bridge.SetPaused(paused);
    pauseBtn.textContent = paused ? 'Resume' : 'Pause';
  });

  resetBtn.addEventListener('click', () => {
    paused = false;
    pauseBtn.textContent = 'Pause';
    bridge.TriggerAction(0, 0);
  });

  function updateMetricsUi(metrics, primCount) {
    document.getElementById('m-score').textContent = String(metrics.score);
    document.getElementById('m-step').textContent = `${metrics.stepDurationMs.toFixed(2)} ms`;
    document.getElementById('m-entities').textContent = String(metrics.entityCount);
    document.getElementById('m-archetypes').textContent = String(metrics.archetypeCount);
    document.getElementById('m-chunks').textContent = String(metrics.chunkCount);
    document.getElementById('m-native').textContent = `${metrics.nativeAllocatedBytes} B`;
    document.getElementById('m-cmds').textContent = String(metrics.totalCommandsApplied);
    document.getElementById('m-snapshot').textContent = `${metrics.lastSnapshotBytes} B`;
    document.getElementById('m-workers').textContent = metrics.multithreadingSupported
      ? `${metrics.workers} threads`
      : '0 (WASM inline)';
    document.getElementById('m-prims').textContent = String(primCount);
    document.getElementById('m-detail').textContent = metrics.detail || '';

    statusPill.textContent = metrics.status;
    statusPill.className = `status-pill ${metrics.status.toLowerCase()}`;
  }

  let lastTime = performance.now();
  let telemetryTick = 0;

  function frame(now) {
    const dt = (now - lastTime) / 1000;
    lastTime = now;

    let moveX = 0;
    let moveY = 0;
    if (keysDown.has('KeyA') || keysDown.has('ArrowLeft')) moveX -= 1;
    if (keysDown.has('KeyD') || keysDown.has('ArrowRight')) moveX += 1;
    if (keysDown.has('KeyW') || keysDown.has('ArrowUp')) moveY -= 1;
    if (keysDown.has('KeyS') || keysDown.has('ArrowDown')) moveY += 1;

    const primary = keysDown.has('Space') || primaryEdge;
    const secondary = keysDown.has('ShiftLeft') || keysDown.has('ShiftRight') || secondaryEdge;

    bridge.Step(
      dt,
      moveX,
      moveY,
      primary,
      secondary,
      pointer.x,
      pointer.y,
      pointer.down,
      pointer.justPressed,
      pointer.justReleased,
      0
    );

    pointer.justPressed = false;
    pointer.justReleased = false;
    primaryEdge = false;
    secondaryEdge = false;

    const count = bridge.GetRenderCommandCount();
    const addr = bridge.GetRenderBufferAddress();
    drawCommands(localHeapViewI32(), localHeapViewF32(), localHeapViewU32(), addr, count);

    if ((telemetryTick++ % 6) === 0) {
      updateMetricsUi(JSON.parse(bridge.GetMetricsJson()), count);
    }

    requestAnimationFrame(frame);
  }

  requestAnimationFrame(frame);
}
