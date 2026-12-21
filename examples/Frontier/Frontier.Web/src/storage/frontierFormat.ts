export const FRONTIER_HEADER_SIZE = 36;
export const FRONTIER_FORMAT_VERSION = 2;

export interface FrontierSaveHeader {
  readonly formatVersion: number;
  readonly seed: number;
  readonly dayCount: number;
  readonly timeOfDay: number;
  readonly colonistCount: number;
  readonly buildingCount: number;
  readonly snapshotByteLength: number;
}

export function parseFrontierHeader(bytes: Uint8Array): FrontierSaveHeader {
  if (bytes.byteLength < FRONTIER_HEADER_SIZE) {
    throw new Error('Save file is too small to contain a valid FRONTIER header.');
  }

  const magic = new TextDecoder().decode(bytes.subarray(0, 8));
  if (magic !== 'FRONTIER') {
    throw new Error('Invalid save file signature (expected FRONTIER header).');
  }

  const dv = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
  const formatVersion = dv.getUint32(8, true);
  if (formatVersion !== FRONTIER_FORMAT_VERSION) {
    throw new Error(`Unsupported save format version ${formatVersion}.`);
  }

  const seed = dv.getUint32(12, true);
  const dayCount = dv.getInt32(16, true);
  const timeOfDay = dv.getFloat32(20, true);
  const colonistCount = dv.getInt32(24, true);
  const buildingCount = dv.getInt32(28, true);
  const snapshotByteLength = dv.getInt32(32, true);
  if (snapshotByteLength <= 0 || snapshotByteLength > bytes.byteLength - FRONTIER_HEADER_SIZE) {
    throw new Error('Corrupted save payload length.');
  }

  return {
    formatVersion,
    seed,
    dayCount,
    timeOfDay,
    colonistCount,
    buildingCount,
    snapshotByteLength,
  };
}
