# Epidemic

A terminal program that simulates an epidemic with a million agents in a
[Roxy DOTS](https://github.com/baliestri/roxy-dots) World. It is not a game and draws nothing on the screen: it writes the
curve as CSV and the map as images.

![An orange ring of infectious agents grows over a blue map and leaves a gray area behind](day-0150.png)

Day 150 of a million agents. Blue is susceptible, orange is infectious, and gray is recovered.

## The model

Agents live in a square map with about 16 of them per cell. Every day:

1. Each agent moves: to a cell beside its own with `local` mixing, or to any cell with `uniform` mixing.
2. A susceptible agent becomes infectious with a probability that grows with the infectious agents in its cell.
3. An agent that was already infectious may recover, and is then immune.

With uniform mixing this is the SIR model of the textbooks, and a test compares both. With local mixing the infection crosses
the map as a wave, with a lower and later peak. The model is a teaching example, not a forecast of any disease.

## What it shows

- **Parallel systems that agree with one thread.** Random numbers are a hash of the seed, the agent, and the day, so there is
  no shared generator, and the result is the same with any number of workers.
- **A job between two groups of a schedule.** The systems count the infectious agents of each cell, an `IJobParallelFor` turns
  the counts into probabilities, and the next group uses them.
- **Threads that write the same memory.** `ParallelCountSystem` is the only place where that happens, with atomic additions, and
  it says so where it suppresses the `ROXY0124` warning.
- **A parallel traversal by hand** that adds up the totals of the day.

## Running

You need the .NET SDK pinned in `global.json`. From the repository root:

```sh
dotnet run --project examples/Epidemic -c Release -- --output=artifacts/epidemic
```

| Argument              | Default      | Meaning                                                               |
| --------------------- | ------------ | --------------------------------------------------------------------- |
| `--agents=`           | `1000000`    | Population, from 1,000 to 10,000,000                                  |
| `--days=`             | `1000`       | The most days to simulate. It ends earlier when nobody is infectious  |
| `--seed=`             | `42`         | Chooses the random numbers                                            |
| `--beta=`, `--gamma=` | `0.4`, `0.1` | Infection and recovery rates per day, from 0 to 10                    |
| `--mixing=`           | `local`      | `local` or `uniform`                                                  |
| `--mode=`             | `parallel`   | `systems`, `parallel`, or `objects`                                   |
| `--output=`           | None         | Directory for `epidemic.csv` and the images. Files there are replaced |
| `--images=`           | `30`         | Days between images                                                   |

The same arguments give the same epidemic in every mode. Another operating system or processor may round differently and give
a slightly different one.

## Benchmark

```sh
dotnet run --project examples/Epidemic -c Release -- --benchmark
```

| Mode       | Simulation                                            |
| ---------- | ----------------------------------------------------- |
| `Systems`  | Components in a World, updated on one thread          |
| `Parallel` | The same World, with a worker pool                    |
| `Objects`  | One object per agent, updated in a loop on one thread |

It simulates 120 days with uniform mixing in every mode, after a warm-up, and prints a Markdown table. `--days=` and `--seed=`
change the epidemic. A loop over objects can also be spread by hand, which this sample does not measure.

There are no published results yet.

## Structure

- `Simulation/` — The rules in `EpidemicModel`, and the two ways of storing agents behind `IEpidemicSimulation`.
- `Output/` — The CSV, the colors of the map, and a small PNG writer.
- `EpidemicOptions.cs`, `EpidemicRun.cs`, `Benchmark.cs` — The command line.

`tests/Epidemic.Tests` compares the modes with each other and the epidemic with theory.
