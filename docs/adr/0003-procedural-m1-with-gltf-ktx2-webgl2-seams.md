# ADR 0003 — Procedural M1 Assets Behind glTF/KTX2 & WebGL2 Seams

- **Status:** Accepted
- **Date:** 2026-12-21

## Context

Delivering a cohesive, playable Milestone 1 vertical slice requires a complete WebGPU pipeline (shadows, terrain,
instanced geometry, water, atmosphere, picking) without blocking initial playability on full binary `glTF`/`GLB` +
`KTX2`/Basis transcoding and a full second WebGL2 shader backend.

## Decision

- Introduce explicit TypeScript boundaries in `Frontier.Web`:
  - `IRenderBackend` (`WebGpuBackend` implemented in M1; future `WebGl2Backend` drops behind the same interface).
  - `IAssetCatalog` (`ProceduralAssetCatalog` generating low-poly meshes keyed by `MeshKind` in M1; future `glTF`/`GLB`
    and `KTX2` loaders replace procedural entries under the same `MeshId` / `MaterialId` contracts).
- If WebGPU is unavailable or the device is lost, `Frontier.Web` surfaces an explicit diagnostic banner without
  crashing or leaking simulation state.

## Consequences

- Milestone 1 achieves a polished 3D isometric baseline quickly with zero external engine dependencies.
- Later milestones can introduce authored `.glb`/`.ktx2` assets and WebGL2 fallback without altering C# simulation,
  extraction, or bridge contracts.
