# Stride Crowd

A desktop [Stride](https://www.stride3d.net) 4.5 game that moves a crowd with
[Roxy DOTS](https://github.com/baliestri/roxy-dots) and draws it in two ways:

| Mode             | Drawing                                                                     |
| ---------------- | --------------------------------------------------------------------------- |
| `Crowd`          | `CrowdRenderer<TTag>` from `Roxy.Entities.Stride`, and one instanced model  |
| `StrideEntities` | One Stride entity with a model per walker, updated from the same transforms |

Both modes share the simulation, model, camera, and lights, so the comparison isolates the cost of drawing. It does not
compare Roxy DOTS with game logic written in Stride scripts. The scene is created in code, without Game Studio.

Stride 4.5 is in beta, and `Roxy.Entities.Stride` is not on NuGet.org yet. The sample builds it from a Git submodule, which
the other samples do not need.

## Running

You need the .NET SDK pinned in `global.json`, and about 2 GB for the packages of the engine. From the repository root:

```sh
git submodule update --init
dotnet run --project examples/Stride.Crowd -c Release
```

On Linux, install the Liberation Sans font, and restore what the asset compiler of Stride needs before the first build:

```sh
dotnet restore external/roxy-dots/tests/Roxy.Entities.Stride.Smoke.Restore
```

- `Space`: Switch between the two modes
- `1`, `2`, `3`: 1,000, 10,000, or 50,000 walkers
- `Esc`: Quit

The screen shows the median and 95th percentile frame time, and the median time spent copying the transforms to the engine.
V-Sync is off, so the frame rate is not limited.

CI runs the sample with Vulkan on Linux x64. It was also tried with Vulkan on Windows, by adding
`-p:StrideGraphicsApi=Vulkan`. Direct3D, the default on Windows, is untested.

## Benchmark

```sh
dotnet run --project examples/Stride.Crowd -c Release -- --benchmark
```

It measures 600 frames of every combination, after a warm-up, and prints a Markdown table. `--frames=<count>` changes the
number of frames.

## Results

These are measurements from one machine, not performance targets. Yours will differ.

AMD Ryzen 5 5600G with Radeon Graphics, NVIDIA GeForce RTX 3060, Windows, 1280x720, Stride 4.5.0,
Vulkan, .NET 10.0.16, Roxy.Entities.Stride 1.3.0

| Entities | Mode           | Frame median (ms) | Frame p95 (ms) | Copy median (ms) |
| -------: | -------------- | ----------------: | -------------: | ---------------: |
|    1,000 | Crowd          |              0.60 |           1.30 |             0.11 |
|    1,000 | StrideEntities |              2.24 |           4.41 |             0.04 |
|   10,000 | Crowd          |              0.98 |           1.52 |             0.61 |
|   10,000 | StrideEntities |              9.77 |          11.94 |             0.32 |
|   50,000 | Crowd          |              2.10 |           2.70 |             1.22 |
|   50,000 | StrideEntities |             51.08 |          62.38 |             1.10 |

`Crowd` copies more, because Stride also needs the inverse of every transform. It saves far more when drawing.

## Structure

- `Simulation/` — The World, its components, and the system that moves the crowd. It never draws.
- `Drawing/` — The two drawing modes behind `ICrowdDrawing`.
- `CrowdScene.cs` — The compositor, camera, lights, and model.
- `CrowdGame.cs` — Owns the simulation and the drawing, handles input, and runs the benchmark.

`tests/Stride.Crowd.Tests` covers the simulation without the engine. Both are in `Roxy.Samples.Stride.slnx`.
