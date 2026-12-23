# Model Crowd

A desktop game that moves a crowd with [Roxy DOTS](https://github.com/baliestri/roxy-dots) and draws it in 3D, on
[MonoGame](https://monogame.net) and on [FNA](https://fna-xna.github.io). Both projects compile the same files in `Shared/`.

| Mode        | Drawing                                                       |
| ----------- | ------------------------------------------------------------- |
| `Instanced` | One draw call, with the poses of the crowd in a vertex buffer |
| `DrawCalls` | One draw call per walker, with `BasicEffect`                  |

Both modes share the simulation, mesh, camera, and light, so the comparison isolates the cost of drawing. It does not
compare Roxy DOTS with another way of moving the crowd, which [Sprite Crowd](../Sprite.Crowd/README.md) does in 2D.

`Pose` is a component with the 16 bytes that the shader reads. Its chunks are copied to the buffer as they are, without
building a matrix per walker.

## Running

You need the .NET SDK pinned in `global.json`. From the repository root:

```sh
dotnet run --project examples/Model.Crowd/MonoGame.Crowd3D -c Release
dotnet run --project examples/Model.Crowd/Fna.Crowd3D -c Release
```

- `Space`: Switch between the two modes
- `1`, `2`, `3`: 1,000, 10,000, or 50,000 walkers
- `Esc`: Quit

The title of the window shows the median and 95th percentile frame time, and the median time that the CPU spent copying the
poses and drawing. V-Sync is off, so the frame rate is not limited.

## Benchmark

```sh
dotnet run --project examples/Model.Crowd/MonoGame.Crowd3D -c Release -- --benchmark
```

It measures 600 frames of every combination, after a warm-up, and prints a Markdown table. `--frames=<count>` changes the
number of frames.

## Results

These are measurements from one machine, not performance targets. Yours will differ.

AMD Ryzen 5 5600G with Radeon Graphics, NVIDIA GeForce RTX 3060, Windows, 1280x720, .NET 10.0.16,
Roxy.Entities 1.3.0

MonoGame 3.8.6:

| Entities | Mode      | Frame median (ms) | Frame p95 (ms) | Draw median (ms) |
| -------: | --------- | ----------------: | -------------: | ---------------: |
|    1,000 | Instanced |              0.27 |           0.43 |             0.01 |
|    1,000 | DrawCalls |              0.68 |           1.15 |             0.64 |
|   10,000 | Instanced |              0.24 |           0.36 |             0.01 |
|   10,000 | DrawCalls |             10.02 |          10.84 |             9.92 |
|   50,000 | Instanced |              0.40 |           0.63 |             0.06 |
|   50,000 | DrawCalls |             49.17 |          52.30 |            48.93 |

FNA.NET 26.2.0:

| Entities | Mode      | Frame median (ms) | Frame p95 (ms) | Draw median (ms) |
| -------: | --------- | ----------------: | -------------: | ---------------: |
|    1,000 | Instanced |              0.35 |           1.69 |             0.03 |
|    1,000 | DrawCalls |              1.63 |           2.79 |             1.35 |
|   10,000 | Instanced |              0.42 |           0.93 |             0.03 |
|   10,000 | DrawCalls |             16.81 |          21.95 |            16.47 |
|   50,000 | Instanced |              0.74 |           1.51 |             0.09 |
|   50,000 | DrawCalls |             79.52 |          89.63 |            79.05 |

`DrawCalls` varies between runs: a second one took 31.74 ms on MonoGame and 70.92 ms on FNA with 50,000 walkers. Differences
of a fraction of a millisecond are within the noise of a single run.

## The shader

`BasicEffect` cannot draw instances, so `Instanced` needs `Shared/Crowd.fx`. Each framework reads its own compiled form,
which is in the repository: `Crowd.mgfx` for MonoGame and `Crowd.fxb` for FNA. Compile both again after changing the source.
On Windows, with `mgfxc` from the `dotnet-mgfxc` 3.8.6.1 tool and `fxc` from the Windows SDK:

```sh
cd examples/Model.Crowd
mgfxc Shared/Crowd.fx MonoGame.Crowd3D/Crowd.mgfx /Profile:OpenGL
fxc /T fx_2_0 /Fo Fna.Crowd3D/Crowd.fxb Shared/Crowd.fx
```

## Structure

- `Shared/Simulation/` — The World, its components, and the system that moves the crowd. It never draws.
- `Shared/Drawing/` — The box, and the two drawing modes behind `ICrowdDrawing`.
- `Shared/CrowdGame.cs` — Owns the simulation and the drawing, handles input, and runs the benchmark.
- `MonoGame.Crowd3D/`, `Fna.Crowd3D/` — One project file and one compiled shader each.

`tests/Model.Crowd.Tests` covers the simulation without opening a window. The sample uses FNA through
[FNA.NET](https://github.com/FNA-NET/FNA), like [Sprite Crowd](../Sprite.Crowd/README.md#fna).
