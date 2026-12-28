# Frontier (Milestone 2)

3D isometric medieval fantasy colony simulation built on [Roxy DOTS](https://github.com/baliestri/roxy-dots),
`.NET 10` (`browser-wasm` + native execution), and a custom TypeScript + WebGPU/WGSL renderer.

## Modules

- `Frontier.Simulation` — Deterministic procedural island generation (`128 × 128`), `TerrainOccupancy` spatial grid,
  immutable `BuildingCatalog` (6 buildings × Levels 1–3), refined production chains (`Planks`, `CutStone`, `Rations`),
  autonomous builder/gatherer schedules, and `.frontier` binary codec over `WorldSnapshot`.
- `Frontier.Rendering` — Revision-cached terrain mesh builder and `48`-byte WGSL-aligned `RenderInstance` extractor
  with dynamic `MeshKind` batching (`Scaffold` + tiered building meshes) and `PickingId -> Entity` lookup.
- `Frontier.Bridge` — Lifetime host (`FrontierHost`), batched placement/upgrade/demolish and `.frontier` save/load
  commands, and `World.GetStatistics()` / `CommandBuffer.GetStatistics()` telemetry snapshots.
- `Frontier.Cli` — Native `.NET 10` headless development runner (`--seed`, `--ticks`, `--save`, `--load`,
  `--verify-snapshot`).
- `Frontier.Wasm` — `[JSExport]` WebAssembly host with linear-memory getters and `--smoke` Node.js check.
- `Frontier.Web` — Vite + TypeScript + WGSL WebGPU renderer, 60 fps terrain heightfield raycast with translucent 3D
  ghost preview, build/upgrade HUD, IndexedDB Save Manager (`frontier-saves`), and `F3` telemetry overlay.

## Controls

- `WASD` / `Arrows` / Right-drag: Pan camera
- `Q` / `E` / Middle-drag: Rotate camera
- Mouse wheel: Zoom camera
- `1`–`6`: Toggle construction mode (`House`, `Lumber Mill`, `Masonry`, `Bakery`, `Warehouse`, `Market`)
- Left-click: Place building in construction mode (hold `Shift` for continuous placement) or select entity
- Right-click / `Esc`: Cancel construction mode or close Save Manager
- `Ctrl+S` / `Saves`: Quick-save or open Save Manager (IndexedDB slots, `60s` auto-save, `.frontier` export/import)
- `F3`: Toggle Roxy DOTS & frame telemetry overlay

## Running Locally

### Native CLI & Tests

```sh
dotnet test --project tests/Frontier.Tests/Frontier.Tests.csproj -c Release -- --minimum-expected-tests 1
dotnet run --project examples/Frontier/Frontier.Cli/Frontier.Cli.csproj -c Release -- --seed 42 --ticks 600 --save colony.frontier --verify-snapshot
dotnet run --project examples/Frontier/Frontier.Cli/Frontier.Cli.csproj -c Release -- --load colony.frontier --ticks 120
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

Or with [devenv](https://devenv.sh):

```sh
devenv tasks run frontier:cli
devenv tasks run frontier:wasm
devenv tasks run frontier:web-check
devenv tasks run frontier:web-dev
```
