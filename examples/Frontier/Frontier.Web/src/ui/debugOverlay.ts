import type { TelemetrySnapshot } from '../render/types';

export class DebugOverlayController {
  private readonly root = document.getElementById('f3-overlay')!;
  private readonly grid = document.getElementById('f3-grid')!;
  private visible = false;

  get isVisible(): boolean {
    return this.visible;
  }

  toggle(): void {
    this.visible = !this.visible;
    this.root.classList.toggle('hidden', !this.visible);
  }

  update(t: TelemetrySnapshot, backendName: string, renderMs: number, frameMs: number): void {
    if (!this.visible) {
      return;
    }

    const rows: Array<[string, string]> = [
      ['Backend', backendName],
      ['Entities', String(t.entityCount)],
      ['Archetypes', String(t.archetypeCount)],
      ['Chunks', String(t.chunkCount)],
      ['Active Payload', `${t.activePayloadBytes} B`],
      ['Peak Payload', `${t.peakPayloadBytes} B`],
      ['Query Plans', String(t.queryPlanCount)],
      ['Cmds Recorded', String(t.commandsRecorded)],
      ['Cmds Executed', String(t.commandsExecuted)],
      ['Resources', `${t.resourceCount} (${t.resourceBytes} B)`],
      ['Workers', t.multithreadingSupported ? `${t.workers}` : '0 (WASM inline)'],
      ['Instances', `${t.instanceCount} (${t.drawBatches} batches)`],
      ['Terrain Rev', String(t.terrainRevision)],
      ['Sim / Extract', `${t.simMs.toFixed(2)} / ${t.extractMs.toFixed(2)} ms`],
      ['Render / Frame', `${renderMs.toFixed(2)} / ${frameMs.toFixed(2)} ms`],
    ];

    this.grid.innerHTML = '';
    for (const [label, value] of rows) {
      const dt = document.createElement('dt');
      dt.textContent = label;
      const dd = document.createElement('dd');
      dd.textContent = value;
      this.grid.append(dt, dd);
    }
  }
}
