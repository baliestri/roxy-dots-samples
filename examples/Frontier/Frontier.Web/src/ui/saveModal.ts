import { downloadFrontierFile, readFrontierFile, type SaveStore } from '../storage/saveStore';

export interface SaveModalCallbacks {
  onExportCurrent: () => Uint8Array;
  onImportBytes: (bytes: Uint8Array) => string;
  onAutosaveToggle: (enabled: boolean) => void;
}

export class SaveModalController {
  private readonly backdrop = document.getElementById('save-modal')!;
  private readonly nameInput = document.getElementById('save-name-input') as HTMLInputElement;
  private readonly statusEl = document.getElementById('save-status')!;
  private readonly listEl = document.getElementById('save-slots-list')!;
  private readonly autosaveChk = document.getElementById('chk-autosave') as HTMLInputElement;
  private readonly fileInput = document.getElementById('input-import-file') as HTMLInputElement;

  constructor(
    private readonly store: SaveStore,
    private readonly callbacks: SaveModalCallbacks,
  ) {
    document.getElementById('btn-close-saves')?.addEventListener('click', () => this.close());
    this.backdrop.addEventListener('click', (e) => {
      if (e.target === this.backdrop) {
        this.close();
      }
    });

    document.getElementById('btn-save-slot')?.addEventListener('click', () => {
      void this.handleCreateSlot();
    });

    document.getElementById('btn-export-file')?.addEventListener('click', () => {
      try {
        const bytes = this.callbacks.onExportCurrent();
        const label = this.nameInput.value.trim() || `frontier-${Date.now()}`;
        downloadFrontierFile(label, bytes);
        this.setStatus(`Exported ${label}.frontier (${bytes.byteLength} bytes).`);
      } catch (err: unknown) {
        this.setStatus(err instanceof Error ? err.message : String(err));
      }
    });

    this.fileInput.addEventListener('change', () => {
      const file = this.fileInput.files?.[0];
      if (!file) {
        return;
      }
      void this.handleImportFile(file);
      this.fileInput.value = '';
    });

    this.autosaveChk.addEventListener('change', () => {
      this.callbacks.onAutosaveToggle(this.autosaveChk.checked);
    });
  }

  get isOpen(): boolean {
    return !this.backdrop.classList.contains('hidden');
  }

  open(): void {
    this.backdrop.classList.remove('hidden');
    this.setStatus('');
    void this.refreshList();
  }

  close(): void {
    this.backdrop.classList.add('hidden');
  }

  async refreshList(): Promise<void> {
    try {
      const slots = await this.store.listSlots();
      this.listEl.innerHTML = '';
      if (slots.length === 0) {
        const empty = document.createElement('li');
        empty.className = 'save-item';
        empty.textContent = 'No saved colonies yet.';
        this.listEl.append(empty);
        return;
      }

      for (const slot of slots) {
        this.listEl.append(this.buildSlotRow(slot));
      }
    } catch (err: unknown) {
      this.setStatus(err instanceof Error ? err.message : String(err));
    }
  }

  private buildSlotRow(slot: Awaited<ReturnType<SaveStore['listSlots']>>[number]): HTMLLIElement {
    const li = document.createElement('li');
    li.className = 'save-item';

    const meta = document.createElement('div');
    meta.className = 'save-meta';
    const title = document.createElement('strong');
    title.textContent = slot.name;
    const sub = document.createElement('span');
    const when = new Date(slot.updatedAt).toLocaleString();
    sub.textContent = `Day ${slot.day} · Pop ${slot.colonists} · Buildings ${slot.buildings} · Seed ${slot.seed} · ${when}`;
    meta.append(title, sub);

    const actions = document.createElement('div');
    actions.className = 'save-actions';

    const loadBtn = document.createElement('button');
    loadBtn.type = 'button';
    loadBtn.className = 'ctrl-btn accent';
    loadBtn.textContent = 'Load';
    loadBtn.addEventListener('click', () => {
      const err = this.callbacks.onImportBytes(slot.bytes);
      if (err) {
        this.setStatus(`Load failed: ${err}`);
      } else {
        this.close();
      }
    });

    const expBtn = document.createElement('button');
    expBtn.type = 'button';
    expBtn.className = 'ctrl-btn';
    expBtn.textContent = '.frontier';
    expBtn.addEventListener('click', () => {
      downloadFrontierFile(slot.name, slot.bytes);
    });

    const delBtn = document.createElement('button');
    delBtn.type = 'button';
    delBtn.className = 'ctrl-btn danger';
    delBtn.textContent = 'Delete';
    delBtn.addEventListener('click', () => {
      void this.store.deleteSlot(slot.id).then(() => this.refreshList());
    });

    actions.append(loadBtn, expBtn, delBtn);
    li.append(meta, actions);
    return li;
  }

  private async handleCreateSlot(): Promise<void> {
    const name = this.nameInput.value.trim() || `Colony ${new Date().toLocaleTimeString()}`;
    const id = name.toLowerCase().replace(/[^a-z0-9_-]+/g, '-') || `slot-${Date.now()}`;
    try {
      const bytes = this.callbacks.onExportCurrent();
      await this.store.saveSlot(id, name, bytes);
      this.nameInput.value = '';
      this.setStatus(`Saved "${name}".`);
      await this.refreshList();
    } catch (err: unknown) {
      this.setStatus(err instanceof Error ? err.message : String(err));
    }
  }

  private async handleImportFile(file: File): Promise<void> {
    try {
      const bytes = await readFrontierFile(file);
      const err = this.callbacks.onImportBytes(bytes);
      if (err) {
        this.setStatus(`Import failed: ${err}`);
        return;
      }
      const slotName = file.name.replace(/\.frontier$/i, '');
      await this.store.saveSlot(`import-${Date.now()}`, slotName, bytes);
      this.setStatus(`Loaded and stored "${slotName}".`);
      this.close();
    } catch (err: unknown) {
      this.setStatus(err instanceof Error ? err.message : String(err));
    }
  }

  private setStatus(message: string): void {
    this.statusEl.textContent = message;
  }
}
