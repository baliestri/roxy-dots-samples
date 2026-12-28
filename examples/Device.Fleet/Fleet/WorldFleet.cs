// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using Roxy.Entities;
using Roxy.Entities.Serialization;

namespace DeviceFleet.Fleet;

/// <summary>Keeps the devices in a World. Only one thread at a time may use it.</summary>
public sealed class WorldFleet : IDeviceFleet {
  private const string EVALUATE = "Evaluate";
  private const string OFFLINE = "Offline";

  private readonly EntityBlueprint _blueprint;
  private readonly PreparedQuery _changed;
  private readonly List<AlertChange> _changes = [];
  private readonly PreparedQuery _devices;
  private readonly Dictionary<uint, Entity> _entities = [];
  private readonly FleetLimits _limits;
  private readonly Schedule _schedule;
  private readonly SummaryWork _summary = new();
  private readonly WorkerPool? _workers;
  private readonly World _world;
  private long _applied;
  private FleetClock _clock = new() { Tick = 1 };
  private long _ignored;

  /// <param name="limits">What the fleet accepts.</param>
  /// <param name="openedAt">The current time.</param>
  /// <param name="workers">The threads that help the calling one. Without them, everything runs on it.</param>
  public WorldFleet(FleetLimits limits, long openedAt, int workers)
    : this(limits, openedAt, workers, []) {
  }

  private WorldFleet(FleetLimits limits, long openedAt, int workers, ReadOnlySpan<byte> snapshot) {
    _limits = limits;
    var runtime = new RuntimeBuilder().AddModule<FleetModule>();
    if (workers > 0) {
      _workers = new WorkerPool(workers);
      runtime.UseWorkers(_workers);
    }

    _world = runtime.Build().CreateWorld();
    try {
      if (snapshot.IsEmpty) {
        _world.SetResource(in _clock);
      }
      else {
        WorldSnapshot.Read(_world, snapshot);
      }

      // Created with every component at once, so that a new device does not pass through other archetypes.
      _blueprint = _world.Blueprint().Add<DeviceId>().Add<Reading>().Add<Alert>().Add<Online>().Prepare();
      _devices = _world.Query().Read<DeviceId>().Read<Reading>().Read<Alert>().Prepare();
      _changed = _world.Query().Read<DeviceId>().Read<Alert>().Changed<Alert>().Prepare();
      _schedule = _world.Schedule()
        .Group(EVALUATE, group => group.Add<EvaluateSystem>())
        .Group(OFFLINE, group => group.Add(new OfflineSystem(openedAt, limits.OfflineAfter)))
        .Build();
      FindEntities();
    }
    catch {
      _world.Dispose();
      _workers?.Dispose();
      throw;
    }
  }

  public void Apply(ReadOnlySpan<DeviceReading> readings, long now) {
    // Creating needs a World without active access, so it comes first.
    foreach (ref readonly var reading in readings)
      if (_entities.Count < _limits.MaximumDevices &&
          !_entities.ContainsKey(reading.Device)) {
        _entities.Add(reading.Device, _blueprint.Create(new DeviceId { Number = reading.Device }));
      }

    var ignored = 0;
    using var scope = _world.Write();
    foreach (ref readonly var reading in readings) {
      if (!_entities.TryGetValue(reading.Device, out var entity)) {
        ignored++;
        continue;
      }

      scope.Set(entity,
        new Reading { Temperature = reading.Temperature, Battery = reading.Battery, ReceivedAt = now });
      if (scope.IsEnabled<Online>(entity)) {
        continue;
      }

      scope.SetEnabled<Online>(entity, true);
      ref var alert = ref scope.Get<Alert>(entity);
      alert = new Alert { Active = alert.Active & ~Alerts.Offline, ChangedAt = now, ChangedTick = _clock.Tick };
    }

    _applied += readings.Length - ignored;
    _ignored += ignored;
  }

  public void Evaluate(long now)
    => Run(EVALUATE, now);

  public void DetectOffline(long now)
    => Run(OFFLINE, now);

  public FleetSummary Summarize() {
    using (var scope = _devices.Read()) {
      scope.ForEachParallel(_summary);
    }

    return _summary.Take().ToSummary(new ReadingCounts(_applied, _ignored));
  }

  public IReadOnlyList<AlertChange> TakeAlertChanges() {
    _changes.Clear();
    using (var scope = _changed.Read()) {
      foreach (var chunk in scope) {
        var devices = chunk.Read<DeviceId>();
        var alerts = chunk.Read<Alert>();
        for (var row = 0; row < devices.Length; row++)
          if (alerts[row].ChangedTick == _clock.Tick) {
            _changes.Add(new AlertChange(devices[row].Number, alerts[row].Active, alerts[row].ChangedAt));
          }
      }
    }

    _clock.Tick++;
    _world.SetResource(in _clock);
    _changes.Sort(static (left, right) => left.Device.CompareTo(right.Device));
    return _changes;
  }

  public bool TryGet(uint device, out DeviceState state) {
    if (!_entities.TryGetValue(device, out var entity)) {
      state = default;
      return false;
    }

    using var scope = _world.Read();
    var reading = scope.Get<Reading>(entity);
    var alert = scope.Get<Alert>(entity);
    state = new DeviceState(new DeviceReading(device, reading.Temperature, reading.Battery), reading.ReceivedAt,
      alert.Active, alert.ChangedAt);
    return true;
  }

  public void Dispose() {
    _schedule.Dispose();
    _world.Dispose();
    _workers?.Dispose();
  }

  /// <summary>Opens the fleet that <see cref="Save" /> wrote.</summary>
  /// <exception cref="InvalidDataException">The bytes are not a whole snapshot.</exception>
  /// <exception cref="InvalidOperationException">The snapshot has other components than this version.</exception>
  public static WorldFleet Restore(ReadOnlySpan<byte> snapshot, FleetLimits limits, long openedAt, int workers)
    => snapshot.IsEmpty
      ? throw new InvalidDataException("The snapshot is empty.")
      : new WorldFleet(limits, openedAt, workers, snapshot);

  /// <summary>Writes the devices, their alerts, and the clock. The counts of readings are left out.</summary>
  public void Save(IBufferWriter<byte> destination)
    => WorldSnapshot.Write(_world, destination);

  /// <summary>Lists the active alerts in no particular order, with the time of their last change.</summary>
  public IReadOnlyList<AlertChange> ListActiveAlerts() {
    var active = new List<AlertChange>();
    using var scope = _devices.Read();
    foreach (var chunk in scope) {
      var devices = chunk.Read<DeviceId>();
      var alerts = chunk.Read<Alert>();
      for (var row = 0; row < devices.Length; row++)
        if (alerts[row].Active != Alerts.None) {
          active.Add(new AlertChange(devices[row].Number, alerts[row].Active, alerts[row].ChangedAt));
        }
    }

    return active;
  }

  private void Run(string group, long now) {
    _clock.Now = now;
    _world.SetResource(in _clock);
    _schedule.Run(group);
  }

  /// <summary>Reads the clock and the devices of a restored World.</summary>
  private void FindEntities() {
    using (var scope = _world.Read()) {
      _clock = scope.Resource<FleetClock>();
    }

    using var devices = _devices.Read();
    foreach (var chunk in devices) {
      var entities = chunk.Entities;
      var numbers = chunk.Read<DeviceId>();
      for (var row = 0; row < numbers.Length; row++) _entities.Add(numbers[row].Number, entities[row]);
    }
  }
}
