import { describe, expect, it } from 'vitest';
import { parseFrontierHeader } from '../src/storage/frontierFormat';

describe('parseFrontierHeader', () => {
  it('parses little-endian FRONTIER v2 header', () => {
    const buf = new ArrayBuffer(48);
    const u8 = new Uint8Array(buf);
    u8.set(new TextEncoder().encode('FRONTIER'), 0);
    const dv = new DataView(buf);
    dv.setUint32(8, 2, true);
    dv.setUint32(12, 42, true);
    dv.setInt32(16, 3, true);
    dv.setFloat32(20, 0.5, true);
    dv.setInt32(24, 14, true);
    dv.setInt32(28, 4, true);
    dv.setInt32(32, 12, true);

    const header = parseFrontierHeader(u8);
    expect(header).toEqual({
      formatVersion: 2,
      seed: 42,
      dayCount: 3,
      timeOfDay: 0.5,
      colonistCount: 14,
      buildingCount: 4,
      snapshotByteLength: 12,
    });
  });

  it('rejects invalid magic header', () => {
    expect(() => parseFrontierHeader(new Uint8Array(40))).toThrow(/FRONTIER/i);
  });
});
