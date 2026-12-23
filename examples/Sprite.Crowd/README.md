# Sprite Crowd

A desktop game that moves a crowd with [Roxy DOTS](https://github.com/baliestri/roxy-dots) and draws it with one
`SpriteBatch`, on [MonoGame](https://monogame.net) and on [FNA](https://fna-xna.github.io). Both projects compile the same
files in `Shared/`.

| Mode       | Simulation                                                      |
| ---------- | --------------------------------------------------------------- |
| `Systems`  | Components in a World, moved by a system on one thread          |
| `Parallel` | The same, with the system marked `[Parallel]` and a worker pool |
| `Objects`  | One object per walker, moved in a loop on one thread            |

All modes run the same movement from the same seed and draw the same squares, so the comparison isolates the cost of
updating. [Model Crowd](../Model.Crowd/README.md) compares ways of drawing a crowd in 3D.

## What to expect

On one thread, moving a few numbers per walker takes about the same time in a system and in a loop over objects that were
allocated one after the other. Do not adopt an ECS for that alone. `Parallel` shows what the storage makes easy: one
attribute spreads the work over threads, and the runtime keeps other systems away from the same data. A loop over objects
can also be spread by hand.

## Running

You need the .NET SDK pinned in `global.json`. From the repository root:

```sh
dotnet run --project examples/Sprite.Crowd/MonoGame.Crowd -c Release
dotnet run --project examples/Sprite.Crowd/Fna.Crowd -c Release
```

- `Space`: Switch between the modes
- `1`, `2`, `3`: 1,000, 10,000, or 50,000 walkers
- `Esc`: Quit

The title of the window shows the median and 95th percentile frame time, and the median time spent updating the crowd.
V-Sync is off, so the frame rate is not limited.

## Benchmark

```sh
dotnet run --project examples/Sprite.Crowd/MonoGame.Crowd -c Release -- --benchmark
```

It measures 600 frames of every combination, after a warm-up, and prints a Markdown table. `--frames=<count>` changes the
number of frames.

## Results

These are measurements from one machine, not performance targets. Yours will differ.

AMD Ryzen 5 5600G with Radeon Graphics, NVIDIA GeForce RTX 3060, Windows, 1280x720, .NET 10.0.16,
Roxy.Entities 1.3.0

MonoGame 3.8.6:

| Entities | Mode     | Frame median (ms) | Frame p95 (ms) | Update median (ms) |
| -------: | -------- | ----------------: | -------------: | -----------------: |
|    1,000 | Systems  |              0.28 |           0.47 |               0.02 |
|    1,000 | Parallel |              0.29 |           0.45 |               0.01 |
|    1,000 | Objects  |              0.24 |           0.41 |               0.01 |
|   10,000 | Systems  |              0.42 |           0.63 |               0.03 |
|   10,000 | Parallel |              0.59 |           0.87 |               0.03 |
|   10,000 | Objects  |              0.55 |           0.81 |               0.03 |
|   50,000 | Systems  |              2.14 |           2.56 |               0.16 |
|   50,000 | Parallel |              2.35 |           3.05 |               0.07 |
|   50,000 | Objects  |              2.24 |           2.64 |               0.15 |

FNA.NET 26.2.0:

| Entities | Mode     | Frame median (ms) | Frame p95 (ms) | Update median (ms) |
| -------: | -------- | ----------------: | -------------: | -----------------: |
|    1,000 | Systems  |              0.35 |           1.44 |               0.02 |
|    1,000 | Parallel |              0.35 |           1.16 |               0.02 |
|    1,000 | Objects  |              0.35 |           0.80 |               0.02 |
|   10,000 | Systems  |              0.66 |           1.48 |               0.03 |
|   10,000 | Parallel |              0.58 |           1.10 |               0.11 |
|   10,000 | Objects  |              0.53 |           1.46 |               0.02 |
|   50,000 | Systems  |              2.15 |           2.62 |               0.11 |
|   50,000 | Parallel |              1.86 |           2.17 |               0.05 |
|   50,000 | Objects  |              2.01 |           2.24 |               0.10 |

Drawing takes most of the frame, so the modes differ in the update column only. `Parallel` pays off at 50,000 walkers;
below that, waking the workers can cost as much as it saves. Differences of a fraction of a millisecond between frames are
within the noise of a single run.

## FNA

FNA has no official NuGet package: its users reference the source and get the native libraries separately. This sample uses
[FNA.NET](https://github.com/FNA-NET/FNA), a third-party fork that packages both. The code uses nothing specific to the fork,
but it was not tried with the official project.

## Structure

- `Shared/Simulation/` — The field, the three modes behind `ICrowdSimulation`, and the World. It never draws.
- `Shared/Drawing/` — The `SpriteBatch` that receives every walker.
- `Shared/CrowdGame.cs` — Owns the simulation and the drawing, handles input, and runs the benchmark.
- `MonoGame.Crowd/`, `Fna.Crowd/` — One project file each.

`tests/Sprite.Crowd.Tests` covers the simulation without opening a window.
