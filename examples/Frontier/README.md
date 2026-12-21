# Frontier (Milestone 1)

3D isometric medieval fantasy colony simulation built on [Roxy DOTS](https://github.com/baliestri/roxy-dots),
`.NET 10` (`browser-wasm` + native execution), and a custom TypeScript + WebGPU/WGSL renderer.

## Modules

- `Frontier.Simulation` — Deterministic procedural island generation (`128 × 128`), ECS components/resources,
  day/night & weather progression, and autonomous colonist gathering schedules.
- `Frontier.Rendering` — Revision-cached terrain mesh builder and `48`-byte WGSL-aligned `RenderInstance` extractor
  with `MeshId` batching and `PickingId -> Entity` lookup.
- `Frontier.Bridge` — Lifetime host (`FrontierHost`), batched control/picking entry points, and `World.GetStatistics()`
  / `CommandBuffer.GetStatistics()` telemetry snapshots.
- `Frontier.Cli` — Native `.NET 10` headless development runner (`--seed`, `--ticks`, `--verify-snapshot`).
- `Frontier.Wasm` — `[JSExport]` WebAssembly host with linear-memory getters and `--smoke` Node.js check.
- `Frontier.Web` — Vite + TypeScript + WGSL WebGPU renderer, isometric camera, HUD, and `F3` telemetry overlay.

## Running Locally

### Native CLI & Tests

```sh
dotnet test --project tests/Frontier.Tests/Frontier.Tests.csproj -c Release -- --minimum-expected-tests 1
dotnet run --project examples/Frontier/Frontier.Cli/Frontier.Cli.csproj -c Release -- --seed 42 --ticks 600 --verify-snapshot
```

### Browser (WebGPU + .NET WASM)

```sh
dotnet publish examples/Frontier/Frontier.Wasm/Frontier.Wasm.csproj -c Release -o artifacts/wasm/frontier-browser-wasm
mkdir -p examples/Frontier/Frontier.Web/public
cp -r artifacts/wasm/frontier-browser-wasm/wwwroot/_framework examples/Frontier/Frontier.Web/public/_framework
cd examples/Frontier/Frontier.Web
pnpm install
pnpm run dev
```

Or via `mise`:

```sh
mise run frontier:cli
mise run frontier:wasm
mise run frontier:web:check
mise run frontier:web:dev
```
