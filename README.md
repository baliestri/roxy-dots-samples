# Roxy DOTS Samples

End-to-end sample applications and interactive mini-games built on
[Roxy DOTS](https://github.com/baliestri/roxy-dots), demonstrating the runtime in plain .NET, in a
simulation that is not a game, in a web service, in browser WebAssembly without a game engine, and inside Godot, Stride,
MonoGame, and FNA.

Every mini-game lives in an engine-agnostic .NET library (`MiniGames`) that steps ECS worlds and writes flat
drawing primitives into an unmanaged `RenderBuffer`. A thin `browser-wasm` host (`MiniGames.Wasm`) forwards
input and reads that buffer directly from WebAssembly linear memory onto an HTML5 Canvas, alongside live ECS
telemetry.

## What it showcases

Six playable mini-games, each exercising a distinct slice of `Roxy.Entities`:

- **Swarm Survival** _(Bullet Heaven)._ Spatial-grid hordes backed by `ArenaAllocator`, `NativeArray<T>`, and
  `NativeList<T>`, chained jobs (`IJob`, `IJobFor`, `IJobParallelFor`, `IJobParallelForBatch`) coordinated
  through `JobHandle.CombineDependencies` and `Dispose(JobHandle)`, `[Parallel]` systems, and
  `OptionalRead<T>` / `OptionalWrite<T>`.
- **Chrono Bricks** _(Brick Breaker + Time Rewind)._ Bricks toggled via `IEnableableComponent`, reactive
  `[WithChanged<T>]` chunk filtering, manual `PreparedQuery` and `QueryColumn<T>` traversal, and ring-buffered
  state Save/Load plus time rewind powered by `WorldSnapshot.Write` and `WorldSnapshot.Read`.
- **Grid Bastion** _(Tower Defense)._ Breadth-first flow fields over `NativeQueue<int>`, a tower registry in
  `NativeHashMap<TKey, TValue>`, `[Resource]` singletons, `Schedule` groups ordered with `[RunBefore<T>]`,
  `[RunAfter<T>]`, and `RunConcurrently()`, and `WorldSnapshot` persistence.
- **Vector Asteroids** _(Arcade Space Shooter)._ Query filters combining `[WithAll<T>]`, `[WithAny<T>]`, and
  `[WithNone<T>]`, external generic component registration via `[Registers<T>]`, `[Input]` step parameters,
  `IEnableableComponent` shield and thruster toggles, and `CommandBuffer` / `DeferredEntity` spawning with
  `CommandBufferStatistics`.
- **Boids Ecosystem** _(Predator-Prey Sandbox)._ Handwritten `IScheduledSystem` and `ISchedulable<T>`
  implementations without source generation, explicit `ScheduleOrder` and `ScheduleAccess` contracts, custom
  `INativeAllocator` byte accounting via `Runtime.CreateWorld(INativeAllocator)`, and `World.GetStatistics()`.
- **Signal Relay** _(Circuit & Sector Cloner)._ Entity-linked circuit nodes (`RelayLink` and `PortalExit`)
  cloned across independent `World` instances via `WorldSnapshot` and `IEntityRemapper` (`RemapComponent`,
  `RemapResource`) without breaking cross-entity references.

## Project structure

- `examples/Frontier` — 3D isometric colony simulation showcase built on `Roxy.Entities`, native `.NET 10`,
  `browser-wasm`, and a custom TypeScript + WebGPU/WGSL renderer (`Frontier.Simulation`, `Frontier.Rendering`,
  `Frontier.Bridge`, `Frontier.Cli`, `Frontier.Wasm`, `Frontier.Web`), with tests in `tests/Frontier.Tests`.
  See [examples/Frontier/README.md](examples/Frontier/README.md) for Frontier-specific instructions.
- `examples/Device.Fleet` — ASP.NET Core service that keeps 100,000 devices in a World, with alerts, a live page, and snapshots
  that survive a restart, with tests in `tests/Device.Fleet.Tests`. See
  [examples/Device.Fleet/README.md](examples/Device.Fleet/README.md).
- `examples/Epidemic` — Terminal program that simulates an epidemic with a million agents, checks it against the SIR model, and
  writes the curve as CSV and the map as images, with tests in `tests/Epidemic.Tests`. See
  [examples/Epidemic/README.md](examples/Epidemic/README.md).
- `examples/Godot.Crowd` — Godot 4.8 desktop project that draws up to 50,000 moving entities through one
  `MultiMesh`, or with one Node per entity for comparison, with tests in `tests/Godot.Crowd.Tests`. See
  [examples/Godot.Crowd/README.md](examples/Godot.Crowd/README.md).
- `examples/Sprite.Crowd` — The same 2D crowd on MonoGame and on FNA, moved by a system, a parallel system, or one object
  per walker for comparison, with tests in `tests/Sprite.Crowd.Tests`. See
  [examples/Sprite.Crowd/README.md](examples/Sprite.Crowd/README.md).
- `examples/Model.Crowd` — A 3D crowd on MonoGame and on FNA, drawn with one instanced call, or with one call per walker for
  comparison, with tests in `tests/Model.Crowd.Tests`. See [examples/Model.Crowd/README.md](examples/Model.Crowd/README.md).
- `examples/Stride.Crowd` — Stride 4.5 game that draws up to 50,000 moving entities through one instanced model, or with one
  Stride entity per walker for comparison, with tests in `tests/Stride.Crowd.Tests`. It is in its own solution,
  `Roxy.Samples.Stride.slnx`, and is the only sample that needs the Git submodule. See
  [examples/Stride.Crowd/README.md](examples/Stride.Crowd/README.md).
- `examples/Crowd.Measurement` — Frame samples, benchmark arguments, and the report that the crowd samples share, with tests
  in `tests/Crowd.Measurement.Tests`.
- `examples/MiniGames` — Engine-independent simulation library (`net10.0`): `GameHost`, `IMiniGame`,
  `TrackingAllocator`, unmanaged `RenderBuffer`, and the six mini-games.
- `examples/MiniGames.Wasm` — `browser-wasm` host exposing `[JSExport]` entry points (`GameBridge`),
  zero-copy typed-array canvas rendering (`wwwroot/renderer.mjs`), live ECS telemetry inspector, and a
  headless `--smoke` runner for Node.js and CI.
- `tests/MiniGames.Tests` — xUnit v3 (`Microsoft.Testing.Platform`) test suite covering `GameHost`,
  `RenderBuffer`, simulation stepping, binary snapshots, entity remapping, and allocator tracking across all
  six mini-games.

## Getting started

The samples require the .NET SDK `10.0.405` or a later patch (pinned in `global.json`). Running or publishing
the WebAssembly hosts also requires the `wasm-tools` workload (`dotnet workload install wasm-tools`). Building
`Frontier.Web` additionally requires `pnpm` (`12+`).

```sh
dotnet build Roxy.Samples.slnx -c Release
dotnet test --solution Roxy.Samples.slnx -c Release -- --minimum-expected-tests 1
```

To run the Frontier native simulation CLI or launch the WebAssembly showcases:

```sh
dotnet run --project examples/Frontier/Frontier.Cli/Frontier.Cli.csproj -c Release -- --seed 42 --ticks 600 --verify-snapshot
dotnet run --project examples/MiniGames.Wasm/MiniGames.Wasm.csproj -c Release
```

### With devenv

On Linux or WSL, [devenv](https://devenv.sh) provides the .NET SDK, Node.js, pnpm, `shellcheck`, `shfmt`, `oxfmt`, and the
libraries that the samples with a window need. It also defines the usual commands as tasks, and `devenv tasks list` shows all
of them:

| Task                                  | Does                                                                                          |
| ------------------------------------- | --------------------------------------------------------------------------------------------- |
| `devenv tasks run roxy:build`         | Builds the solution in Debug, or in Release with `roxy:build-release`                         |
| `devenv tasks run roxy:test`          | Runs all tests in Debug, or in Release with `roxy:test-release`                               |
| `devenv tasks run roxy:validate`      | Builds, inspects, formats, lints, and tests, then checks Device.Fleet, Epidemic, and Frontier |
| `devenv tasks run frontier:cli`       | Runs the native Frontier simulation and verifies its snapshot                                 |
| `devenv tasks run frontier:web-dev`   | Builds Frontier.Wasm and starts the development server of Frontier.Web                        |
| `devenv tasks run frontier:web-check` | Checks, tests, and builds Frontier.Web                                                        |
| `devenv tasks run games:run`          | Serves the mini-games for the browser                                                         |
| `devenv tasks run games:wasm`         | Publishes the mini-games and runs them on Node.js, or with Emscripten AOT in `games:wasm-aot` |
| `devenv tasks run fleet:run`          | Starts the device fleet service with simulated devices                                        |
| `devenv tasks run fleet:benchmark`    | Compares the device fleet in a World and in a concurrent dictionary                           |
| `devenv tasks run epidemic:run`       | Simulates an epidemic with a million agents and writes its curve and maps                     |
| `devenv tasks run epidemic:benchmark` | Compares the ways of simulating the epidemic                                                  |
| `devenv tasks run monogame:crowd`     | Runs the 2D crowd on MonoGame, or the 3D crowd with `monogame:crowd3d`                        |
| `devenv tasks run fna:crowd`          | Runs the 2D crowd on FNA, or the 3D crowd with `fna:crowd3d`                                  |
| `devenv tasks run stride:crowd`       | Runs the Stride crowd (Linux x64)                                                             |
| `devenv tasks run stride:validate`    | Builds, inspects, formats, and tests the Stride sample (Linux x64)                            |
| `devenv tasks run godot:smoke`        | Runs the Godot crowd in the headless engine (Linux x64)                                       |
| `devenv tasks run monogame-fna:smoke` | Runs the crowds on MonoGame and FNA in a virtual display (Linux x64)                          |
| `devenv tasks run stride:smoke`       | Runs the Stride crowd in a virtual display (Linux x64)                                        |

The samples with a window use the drivers of Mesa, not a proprietary driver of the system. On WSL, MonoGame and FNA reach the
GPU, but Stride is drawn by the processor, so do not measure it there.

The SDK of devenv is read-only, so there `dotnet workload install wasm-tools` writes to `~/.dotnet`.

With [mise](https://mise.jdx.dev), `mise.toml` installs the .NET SDK, Node.js, and pnpm, and has no tasks. The commands of each
task are in [`devenv.nix`](devenv.nix).

## Documentation

For runtime concepts, architecture, and API reference, see the upstream
[Roxy DOTS](https://github.com/baliestri/roxy-dots) repository.

## License

Roxy DOTS Samples is released under the [zlib/libpng License](LICENSE.md).
