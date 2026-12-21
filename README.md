# Roxy DOTS Samples

End-to-end sample applications and interactive mini-games built on
[Roxy DOTS](https://github.com/baliestri/roxy-dots), demonstrating the runtime in plain .NET and browser
WebAssembly without a game engine.

Every simulation lives in an engine-agnostic .NET library (`Roxy.Examples.Games`) that steps ECS worlds and
writes flat drawing primitives into an unmanaged `RenderBuffer`. A thin `browser-wasm` host
(`Roxy.Examples.Games.Wasm`) forwards input and reads that buffer directly from WebAssembly linear memory onto
an HTML5 Canvas, alongside live ECS telemetry.

## What it showcases

Six playable mini-games, each exercising a distinct slice of `Roxy.Entities`:

- **Swarm Survival** *(Bullet Heaven).* Spatial-grid hordes backed by `ArenaAllocator`, `NativeArray<T>`, and
  `NativeList<T>`, chained jobs (`IJob`, `IJobFor`, `IJobParallelFor`, `IJobParallelForBatch`) coordinated
  through `JobHandle.CombineDependencies` and `Dispose(JobHandle)`, `[Parallel]` systems, and
  `OptionalRead<T>` / `OptionalWrite<T>`.
- **Chrono Bricks** *(Brick Breaker + Time Rewind).* Bricks toggled via `IEnableableComponent`, reactive
  `[WithChanged<T>]` chunk filtering, manual `PreparedQuery` and `QueryColumn<T>` traversal, and ring-buffered
  state Save/Load plus time rewind powered by `WorldSnapshot.Write` and `WorldSnapshot.Read`.
- **Grid Bastion** *(Tower Defense).* Breadth-first flow fields over `NativeQueue<int>`, a tower registry in
  `NativeHashMap<TKey, TValue>`, `[Resource]` singletons, `Schedule` groups ordered with `[RunBefore<T>]`,
  `[RunAfter<T>]`, and `RunConcurrently()`, and `WorldSnapshot` persistence.
- **Vector Asteroids** *(Arcade Space Shooter).* Query filters combining `[WithAll<T>]`, `[WithAny<T>]`, and
  `[WithNone<T>]`, external generic component registration via `[Registers<T>]`, `[Input]` step parameters,
  `IEnableableComponent` shield and thruster toggles, and `CommandBuffer` / `DeferredEntity` spawning with
  `CommandBufferStatistics`.
- **Boids Ecosystem** *(Predator-Prey Sandbox).* Handwritten `IScheduledSystem` and `ISchedulable<T>`
  implementations without source generation, explicit `ScheduleOrder` and `ScheduleAccess` contracts, custom
  `INativeAllocator` byte accounting via `Runtime.CreateWorld(INativeAllocator)`, and `World.GetStatistics()`.
- **Signal Relay** *(Circuit & Sector Cloner).* Entity-linked circuit nodes (`RelayLink` and `PortalExit`)
  cloned across independent `World` instances via `WorldSnapshot` and `IEntityRemapper` (`RemapComponent`,
  `RemapResource`) without breaking cross-entity references.

## Project structure

- `examples/Roxy.Examples.Games` — Engine-independent simulation library (`net10.0`): `GameHost`, `IMiniGame`,
  `TrackingAllocator`, unmanaged `RenderBuffer`, and the six mini-games.
- `examples/Roxy.Examples.Games.Wasm` — `browser-wasm` host exposing `[JSExport]` entry points (`GameBridge`),
  zero-copy typed-array canvas rendering (`wwwroot/renderer.mjs`), live ECS telemetry inspector, and a
  headless `--smoke` runner for Node.js and CI.
- `tests/Roxy.Examples.Games.Tests` — xUnit v3 (`Microsoft.Testing.Platform`) test suite covering `GameHost`,
  `RenderBuffer`, simulation stepping, binary snapshots, entity remapping, and allocator tracking across all
  six mini-games.

## Getting started

The samples require the .NET SDK `10.0.405` or a later patch (pinned in `global.json`). Running or publishing
the WebAssembly host also requires the `wasm-tools` workload (`dotnet workload install wasm-tools`).

```sh
dotnet build Roxy.Samples.slnx -c Release
dotnet test --solution Roxy.Samples.slnx -c Release -- --minimum-expected-tests 1
```

To launch the interactive WebAssembly showcase in a browser:

```sh
dotnet run --project examples/Roxy.Examples.Games.Wasm/Roxy.Examples.Games.Wasm.csproj -c Release
```

If you use [mise](https://mise.jdx.dev/), `mise.toml` defines shortcuts for building, testing, static
analysis, and Node.js WebAssembly smoke runs (including optional Emscripten AOT):

```sh
mise run games:run        # Run the interactive browser showcase
mise run games:wasm       # Publish and smoke-test browser-wasm on Node.js
mise run games:wasm:aot   # Publish with Emscripten AOT and smoke-test on Node.js
mise run validate         # Build, InspectCode, CleanupCode, and Debug/Release tests
```

## Documentation

For runtime concepts, architecture, and API reference, see the upstream
[Roxy DOTS](https://github.com/baliestri/roxy-dots) repository.

## License

Roxy DOTS Samples is released under the [zlib/libpng License](LICENSE.md).
