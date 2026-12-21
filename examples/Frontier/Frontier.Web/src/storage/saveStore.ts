import { parseFrontierHeader } from './frontierFormat';

const DB_NAME = 'frontier-saves';
const DB_VERSION = 1;
const STORE_NAME = 'saves';
export const AUTOSAVE_SLOT_ID = 'autosave';

export interface SaveSlotRecord {
  readonly id: string;
  readonly name: string;
  readonly seed: number;
  readonly day: number;
  readonly colonists: number;
  readonly buildings: number;
  readonly updatedAt: number;
  readonly bytes: Uint8Array;
}

function awaitRequest<T>(req: IDBRequest<T>, errorMessage: string): Promise<T> {
  return new Promise((resolve, reject) => {
    req.addEventListener('success', () => resolve(req.result), { once: true });
    req.addEventListener('error', () => reject(req.error ?? new Error(errorMessage)), { once: true });
  });
}

export class SaveStore {
  private dbPromise: Promise<IDBDatabase> | null = null;

  async listSlots(): Promise<SaveSlotRecord[]> {
    const db = await this.openDb();
    const tx = db.transaction(STORE_NAME, 'readonly');
    const records = (await awaitRequest(tx.objectStore(STORE_NAME).getAll(), 'Failed to list save slots.')) ?? [];
    (records as SaveSlotRecord[]).sort((a, b) => b.updatedAt - a.updatedAt);
    return records as SaveSlotRecord[];
  }

  async saveSlot(id: string, name: string, bytes: Uint8Array): Promise<SaveSlotRecord> {
    const header = parseFrontierHeader(bytes);
    const record: SaveSlotRecord = {
      id,
      name,
      seed: header.seed,
      day: header.dayCount,
      colonists: header.colonistCount,
      buildings: header.buildingCount,
      updatedAt: Date.now(),
      bytes: Uint8Array.from(bytes),
    };

    const db = await this.openDb();
    const tx = db.transaction(STORE_NAME, 'readwrite');
    await awaitRequest(tx.objectStore(STORE_NAME).put(record), 'Failed to store save slot.');
    return record;
  }

  async loadSlot(id: string): Promise<SaveSlotRecord | null> {
    const db = await this.openDb();
    const tx = db.transaction(STORE_NAME, 'readonly');
    const result = await awaitRequest(tx.objectStore(STORE_NAME).get(id), 'Failed to load save slot.');
    return (result as SaveSlotRecord | undefined) ?? null;
  }

  async deleteSlot(id: string): Promise<void> {
    const db = await this.openDb();
    const tx = db.transaction(STORE_NAME, 'readwrite');
    await awaitRequest(tx.objectStore(STORE_NAME).delete(id), 'Failed to delete save slot.');
  }

  private openDb(): Promise<IDBDatabase> {
    if (this.dbPromise) {
      return this.dbPromise;
    }

    this.dbPromise = new Promise((resolve, reject) => {
      if (typeof indexedDB === 'undefined') {
        reject(new Error('IndexedDB is unavailable in this environment.'));
        return;
      }

      const req = indexedDB.open(DB_NAME, DB_VERSION);
      req.addEventListener(
        'upgradeneeded',
        () => {
          const db = req.result;
          if (!db.objectStoreNames.contains(STORE_NAME)) {
            db.createObjectStore(STORE_NAME, { keyPath: 'id' });
          }
        },
        { once: true },
      );
      req.addEventListener('success', () => resolve(req.result), { once: true });
      req.addEventListener('error', () => reject(req.error ?? new Error('Unable to open IndexedDB save store.')), {
        once: true,
      });
    });
    return this.dbPromise;
  }
}

export function downloadFrontierFile(filename: string, bytes: Uint8Array): void {
  const safeBytes = Uint8Array.from(bytes);
  const blob = new Blob([safeBytes], { type: 'application/octet-stream' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename.endsWith('.frontier') ? filename : `${filename}.frontier`;
  link.click();
  URL.revokeObjectURL(url);
}

export async function readFrontierFile(file: File): Promise<Uint8Array> {
  const buffer = await file.arrayBuffer();
  const bytes = new Uint8Array(buffer);
  parseFrontierHeader(bytes);
  return bytes;
}
