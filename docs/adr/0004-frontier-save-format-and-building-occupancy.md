# ADR 0004 — Binary `.frontier` Save Envelope & Deterministic Occupancy Reconstruction

- **Status:** Accepted
- **Date:** 2026-12-21

## Context

Milestone 2 introduces settlement construction, building upgrades (Levels 1–3), refined economy chains, and persistent
browser + CLI world saving. Serializing the entire `128 × 128` `TerrainGrid` and `TerrainOccupancy` arrays alongside
every ECS save would bloat IndexedDB payloads and duplicate deterministic heightfield generation. Meanwhile,
browser save managers need fast slot listing metadata (`Seed`, `DayCount`, `ColonistCount`, `BuildingCount`) without
allocating or restoring a full ECS world just to render the save modal.

## Decision

1. **Versioned `.frontier` Envelope (`FrontierSaveCodec`):**
   - Prefix `Roxy.Entities.Serialization.WorldSnapshot` bytes (with `IncludeResources = true`) with a compact
     `36`-byte little-endian header: `"FRONTIER"` magic (`8` bytes), `FormatVersion = 2`, `Seed`, `DayCount`,
     `TimeOfDay`, `ColonistCount`, `BuildingCount`, and `SnapshotByteLength`.
   - Share the exact same binary format between `Frontier.Cli` (`--save` / `--load`) and `Frontier.Web` IndexedDB /
     file export-import.
2. **Deterministic Terrain & Occupancy Rebuild on Load (`FrontierSimulation.TryLoadSave`):**
   - Restore ECS state into a candidate `World` first, regenerate `TerrainGrid` via `IslandGenerator.GenerateTerrain`,
     bump `IslandMetadata.TerrainRevision`, re-resolve `ColonyStockpile.CampEntity` from `CampTag`, and rebuild
     `TerrainOccupancy` from terrain slope/walkability plus restored `CampTag`, `ResourceNode`, and `BuildingState`
     entities.
   - Swap live state atomically only after deserialization succeeds, leaving an active colony intact if corrupted or
     incompatible bytes are imported.

## Consequences

- Typical M2 `.frontier` saves stay compact (`~35–45 KB`) while remaining fully self-describing for UI lists.
- Saves are portable between browser IndexedDB downloads and native `.NET 10` CLI debugging.
- Future breaking schema changes increment `FormatVersion` cleanly with clear user diagnostics.
