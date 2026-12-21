# ADR 0002 — Zero-Copy Linear Memory Exchange Across WASM

- **Status:** Accepted
- **Date:** 2026-12-21

## Context

Per-entity JavaScript interop or JSON serialization between C# and TypeScript creates GC pressure and marshaling
overhead on every frame. Additionally, GitHub Pages does not emit custom `COOP`/`COEP` headers required for
`SharedArrayBuffer` by default.

## Decision

Exchange render state using fixed-layout, `blittable` native structs stored in Roxy `NativeArray<T>` /
`NativeList<T>` buffers inside WASM linear memory:

- `TerrainVertex` (`32` bytes): static indexed island mesh rebuilt and uploaded only when
  `IslandMetadata.TerrainRevision` changes.
- `RenderInstance` (`48` bytes = `3 × vec4` aligned for WGSL): position/yaw, scale/packed RGBA tint, and
  `MeshId` / `MaterialId` / `PickingId` / `VisualFlags`, bucketed contiguously by `MeshId` for batched
  `drawIndexed` calls.
- `RenderEnvironmentState` (`80` bytes = `5 × vec4`): day/night solar vectors, ambient/fog colors, and active
  selection ID.
- `Frontier.Wasm` exports raw buffer addresses and counts; `Frontier.Web` reads `localHeapViewF32()` /
  `localHeapViewU32()` / `localHeapViewU8()` and submits contiguous GPU uploads via `device.queue.writeBuffer`.
- Picking uses an on-demand `1×1` `r32uint` GPU render pass on pointer click, mapping `PickingId` back to the exact
  `Entity` in `RenderExtractor` in O(1) time.

## Consequences

- Zero managed allocations and zero JSON serialization on the per-frame render hot path.
- Static layout tests in `Frontier.Tests` enforce `Marshal.SizeOf` and `Marshal.OffsetOf` parity with WGSL.
