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
updating. MonoGame and FNA have no scene nodes, so there is no cost per node to remove.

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
number of frames. No results are published here yet.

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
