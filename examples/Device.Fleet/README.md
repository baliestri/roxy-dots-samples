# Device Fleet

An ASP.NET Core service that keeps the state of 100,000 devices in a [Roxy DOTS](https://github.com/baliestri/roxy-dots)
World. It receives readings over HTTP, updates the fleet on a fixed tick, raises alerts, and continues where it stopped after
a restart.

## Running

You need the .NET SDK pinned in `global.json`. From the repository root:

```sh
dotnet run --project examples/Device.Fleet -c Release
```

Open <http://localhost:5080>. The service starts with 100,000 simulated devices, and the page shows them live. High temperature,
low battery, and offline alerts all appear within about a minute.

> [!WARNING]
> There is no authentication. The service listens only on this machine. Do not expose it as it is.

## API

| Route               | Answers                                                                                        |
| ------------------- | ---------------------------------------------------------------------------------------------- |
| `POST /readings`    | 202 when the batch was accepted, 400 when it is invalid, 413 over 2 MB, 503 when too many wait |
| `GET /fleet`        | Totals, temperatures, readings, and the time of the last tick, up to one second old            |
| `GET /alerts`       | Active alerts by kind, and the 100 most recent changes, up to one second old                   |
| `GET /devices/{id}` | One device as of the next tick, 404 when it never reported                                     |
| `GET /events`       | The first two together, as Server-Sent Events, once per second                                 |

```sh
curl -i localhost:5080/readings -H 'Content-Type: application/json' \
  -d '[{ "device": 500000, "temperature": 85, "battery": 12 }]'
curl localhost:5080/devices/500000
```

A batch has from 1 to 10,000 readings. Devices are numbers from 1, and appear with their first reading. One invalid reading
rejects its whole batch.

## What it shows

**A World behind a web server.** A World accepts one thread at a time, and a web server has many. One loop owns the World, and
requests reach it in three ways:

- Batches of readings wait in a bounded queue until the next tick. When it is full, the answer is 503, and memory does not grow.
- The totals and the alerts are an immutable copy that the loop publishes once per second.
- A question about one device waits in another queue, and the loop answers it at the next tick.

**Systems that seldom write.** `EvaluateSystem` and `OfflineSystem` read every online device, and record a command only when an
alert changes. A `Changed<Alert>` query then visits only the chunks with news. The filter works per chunk, so it would not help
with the readings, which touch almost every chunk at every tick.

**Components that can be disabled.** A device that goes offline disables its `Online` component, and stays in its chunk.

**Blueprints.** New devices start with all their components, instead of moving to another chunk for each one.

**Snapshots.** The loop copies the whole World to memory, and a task writes the file while the loop goes on.

## What a restart keeps

- **A normal stop** (<kbd>Ctrl</kbd>+<kbd>C</kbd>) applies and saves everything that was accepted. If it cannot, the exit code is 1.
- **A crash** loses what arrived after the last snapshot, up to about a minute. A 202 means that the batch is in memory, not on
  the disk.
- **A damaged snapshot** stops the service at the start. The message names the file, and nothing changes it.

The state is in `examples/Device.Fleet/data/`. Delete the directory to start with an empty fleet. After a restart, a device has
the full time to report before it is offline, and the counts of readings start at zero.

## Configuration

Every key is in [appsettings.json](appsettings.json). Change one in the command line:

```sh
dotnet run --project examples/Device.Fleet -c Release -- --Simulator:Enabled=false --Fleet:Workers=3
```

Or with environment variables. .NET does not read `.env` files, so the shell loads it:

```sh
cp examples/Device.Fleet/.env.example examples/Device.Fleet/.env
(set -a; . examples/Device.Fleet/.env; dotnet run --project examples/Device.Fleet -c Release)
```

| Key                         | Default               | Meaning                                                 |
| --------------------------- | --------------------- | ------------------------------------------------------- |
| `Fleet:TickMilliseconds`    | `100`                 | Time between ticks                                      |
| `Fleet:OfflineAfterSeconds` | `30`                  | Silence that makes a device offline                     |
| `Fleet:MaximumDevices`      | `1000000`             | Readings that would create more devices are ignored     |
| `Fleet:PendingBatches`      | `256`                 | Batches that can wait for a tick                        |
| `Fleet:Workers`             | `0`                   | Threads that help the loop                              |
| `Fleet:SnapshotPath`        | `data/fleet.snapshot` | From `examples/Device.Fleet`. Empty turns snapshots off |
| `Fleet:SnapshotSeconds`     | `60`                  | Time between snapshots                                  |
| `Simulator:Enabled`         | `true`                | Whether to simulate devices                             |
| `Simulator:Devices`         | `100000`              | Simulated devices, numbered from 1                      |
| `Simulator:ReportSeconds`   | `10`                  | Time between two readings of a device                   |

## Benchmark

```sh
dotnet run --project examples/Device.Fleet -c Release -- --benchmark
```

It compares the World with one object per device in a `ConcurrentDictionary`, the usual way to share state between requests:

- **Ingestion** is applying readings from 4 producers. They write to the dictionary directly, and to the World through a queue
  that one thread empties.
- **Sweep** is evaluating the alerts, finding offline devices, and adding up the fleet. The dictionary does it in three passes,
  like the World. One pass written by hand would be faster, and harder to change.

`--rounds=` changes how many times each case is measured, 20 by default.

There are no published results yet.

## Structure

- `Fleet/` — The rules in `FleetRules`, and the two ways of storing devices behind `IDeviceFleet`. It does not use ASP.NET Core.
- `Service/` — The loop, the queues, the routes, the snapshot file, and the simulator.
- `Benchmark/` — The comparison.
- `wwwroot/` — The page, without a framework or a build.

`tests/Device.Fleet.Tests` compares the two fleets, and starts the real service on a free port.
