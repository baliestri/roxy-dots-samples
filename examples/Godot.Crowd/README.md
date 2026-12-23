# Godot Crowd

A desktop [Godot](https://godotengine.org) 4.8 project that moves a crowd with
[Roxy DOTS](https://github.com/baliestri/roxy-dots) and draws it in two ways:

| Mode    | Drawing                                                               |
| ------- | --------------------------------------------------------------------- |
| `Crowd` | `CrowdRenderer<TTag>` from `Roxy.Entities.Godot`, and one `MultiMesh` |
| `Nodes` | One `MeshInstance3D` per entity, updated from the same transforms     |

Both modes share the simulation, mesh, material, camera, and light, so the comparison isolates the cost of drawing. It
does not compare Roxy DOTS with game logic written in Nodes.

## Running

You need the .NET edition of Godot 4.8 and the .NET SDK pinned in `global.json`. Import `project.godot` in the editor and
press `F5`.

- `Space`: Switch between the two modes
- `1`, `2`, `3`: 1,000, 10,000, or 50,000 entities
- `Esc`: Quit

The screen shows the median and 95th percentile frame time, and the median time spent copying the transforms to the
engine. V-Sync is off, so the frame rate is not limited.

## Benchmark

Build the project, then start the engine from the repository root with the arguments after `--`:

```sh
dotnet build examples/Godot.Crowd
godot --path examples/Godot.Crowd -- --benchmark
```

It measures 600 frames of every combination, after a warm-up, and prints a Markdown table. `--frames=<count>` changes the
number of frames. Keep the window visible: Godot slows down when it cannot draw, which also happens with `--headless`.

## Results

These are measurements from one machine, not performance targets. Yours will differ.

AMD Ryzen 5 5600G with Radeon Graphics, NVIDIA GeForce RTX 3060, Windows, 1280x720, Godot 4.8-stable (official),
forward_plus, .NET 11.0.1, Roxy.Entities.Godot 1.2.0

| Entities | Mode  | Frame median (ms) | Frame p95 (ms) | Copy median (ms) |
| -------: | ----- | ----------------: | -------------: | ---------------: |
|    1,000 | Crowd |              0.78 |           1.60 |             0.03 |
|    1,000 | Nodes |              1.02 |           1.88 |             0.11 |
|   10,000 | Crowd |              0.61 |           1.21 |             0.06 |
|   10,000 | Nodes |             10.12 |          12.19 |             2.14 |
|   50,000 | Crowd |              1.49 |           2.17 |             0.81 |
|   50,000 | Nodes |             61.82 |          78.47 |            11.78 |

Differences of a fraction of a millisecond between rows are within the noise of a single run.

## Structure

- `Simulation/` — The World, its components, and the system that moves the crowd. It never draws.
- `Drawing/` — The two drawing modes behind `ICrowdDrawing`.
- `Main.cs` — Owns the simulation and the drawing, handles input, and runs the benchmark.

`examples/Crowd.Measurement` has the frame samples, benchmark arguments, and report that all crowd samples share.
`tests/Godot.Crowd.Tests` covers the simulation without the engine.
