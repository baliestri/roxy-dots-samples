# ADR 0001 — Frontier Module Isolation

- **Status:** Accepted
- **Date:** 2026-12-21

## Context

Frontier is a 3D isometric colony simulation running on Roxy DOTS (`Roxy.Entities` `1.0.0`), targeting both native
`.NET 10` development/testing and `browser-wasm` + WebGPU in the browser. Coupling ECS simulation systems to browser
interop, DOM APIs, or graphics-API types would prevent headless native execution, break determinism tests, and leak
presentation concerns into gameplay truth.

## Decision

Organize Frontier into a strict directed acyclic graph of modules:

- `Frontier.Simulation` references only `Roxy.Entities`. It owns procedural generation, ECS components/resources,
  schedules, and game rules.
- `Frontier.Rendering` references `Frontier.Simulation` and `Roxy.Entities`. It extracts platform-neutral
  *blittable* geometry, instance batches, and lighting/environment uniforms.
- `Frontier.Bridge` references `Frontier.Simulation` and `Frontier.Rendering`. It coordinates lifetime, input/time
  controls, picking resolution, and low-frequency JSON HUD/telemetry snapshots.
- `Frontier.Cli` (native console runner) and `Frontier.Wasm` (`[JSExport]` browser host) sit at the platform edges,
  while `Frontier.Web` owns WebGPU/WGSL rendering, camera controls, and HTML/CSS presentation.

## Consequences

- Simulation systems and `WorldSnapshot` persistence run identically on native `.NET 10` (`WorkerPool` multi-threaded)
  and `browser-wasm` (`WorkerPool` single-threaded fallback).
- Swapping or extending render backends in `Frontier.Web` requires zero changes in C# simulation assemblies.
