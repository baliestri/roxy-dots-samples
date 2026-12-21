// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using Roxy.Entities.Serialization;
using Roxy.Examples.Games.Core;
using static Roxy.Examples.Games.Games.SignalRelay.RelayComponents;

namespace Roxy.Examples.Games.Games.SignalRelay;

public sealed class SignalRelayGame : IMiniGame {
  private readonly static GameMetadata _metadata = new() {
    Id = "relay",
    Title = "Signal Relay",
    Genre = "Circuit & Sector Cloner",
    Summary =
      "Entity-linked circuit nodes (RelayLink / PortalExit) cloned across worlds via WorldSnapshot + IEntityRemapper without breaking references.",
    ControlsHint =
      "Click source and target nodes to link relays. Clone Sector copies the live circuit into a second World via IEntityRemapper.",
    FeatureBadges = [
      "IEntityRemapper", "RemapComponent", "RemapResource", "WorldSnapshot.Write/Read",
      "SnapshotOptions", "QueryReadScope", "QueryWriteScope", "Multi-World"
    ],
    Actions = [
      new GameActionDescriptor(GameAction.CloneSector, "Clone Sector (World 2)"),
      new GameActionDescriptor(GameAction.SaveSnapshot, "Save Blueprint"),
      new GameActionDescriptor(GameAction.LoadBlueprint, "Load Blueprint")
    ]
  };

  private readonly PreparedQuery _mainNodeQuery;
  private readonly PreparedQuery _mainNodeReadQuery;
  private readonly World _mainWorld;
  private readonly RelayRemapper _remapper = new();

  private readonly Runtime _runtime;
  private byte[]? _blueprintBytes;
  private bool _disposed;
  private int _lastSnapshotBytes;
  private PreparedQuery? _previewNodeQuery;
  private PreparedQuery? _previewNodeReadQuery;
  private World? _previewWorld;
  private float _pulseAccum;

  public SignalRelayGame(WorkerPool? workers = null) {
    var builder = new RuntimeBuilder()
      .RegisterTag<RelayNodeTag>(nameof(RelayNodeTag))
      .RegisterComponent<RelayNode>(nameof(RelayNode))
      .RegisterComponent<RelayLink>(nameof(RelayLink))
      .RegisterComponent<PortalExit>(nameof(PortalExit))
      .RegisterResource<RelayBoardState>("relay-state");

    if (workers is not null) {
      builder.UseWorkers(workers);
    }

    _runtime = builder.Build();
    _mainWorld = _runtime.CreateWorld();
    _mainNodeQuery = _mainWorld.Query().All<RelayNodeTag>().Write<RelayNode>().Prepare();
    _mainNodeReadQuery = _mainWorld.Query().All<RelayNodeTag>().Read<RelayNode>().Prepare();
    SeedStarterCircuit();
  }

  public GameMetadata Metadata => _metadata;

  public void Step(in InputFrame input, float deltaTime) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (deltaTime <= 0f) {
      return;
    }

    if (input.PointerJustPressed) {
      HandleNodeSelection(input.PointerX, input.PointerY);
    }

    _pulseAccum += deltaTime;
    if (_pulseAccum < 0.12f) {
      return;
    }

    _pulseAccum -= 0.12f;
    PropagateCircuit(_mainWorld, _mainNodeQuery, _mainNodeReadQuery);
    if (_previewWorld is not null &&
        _previewNodeQuery is not null &&
        _previewNodeReadQuery is not null) {
      PropagateCircuit(_previewWorld, _previewNodeQuery, _previewNodeReadQuery);
    }
  }

  public void TriggerAction(GameAction action, int argument = 0) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    _ = argument;
    switch (action) {
      case GameAction.CloneSector:
        CloneSectorToPreviewWorld();
        break;
      case GameAction.SaveSnapshot:
        _blueprintBytes = CaptureMainSnapshot();
        _lastSnapshotBytes = _blueprintBytes.Length;
        break;
      case GameAction.LoadBlueprint:
        if (_blueprintBytes is not null) {
          RestoreBlueprint(_blueprintBytes);
        }

        break;
    }
  }

  public void Render(RenderBuffer buffer) {
    ObjectDisposedException.ThrowIf(_disposed, this);
    buffer.AddFilledRect(0f, 0f, RenderBuffer.LOGICAL_WIDTH, RenderBuffer.LOGICAL_HEIGHT,
      RenderCommand.Color(11, 16, 24));
    buffer.AddLine(480f, 20f, 480f, RenderBuffer.LOGICAL_HEIGHT - 20f, 2f, RenderCommand.Color(35, 48, 66));

    DrawCircuit(_mainWorld, _mainNodeReadQuery, 0f, buffer);
    if (_previewWorld is not null &&
        _previewNodeReadQuery is not null) {
      DrawCircuit(_previewWorld, _previewNodeReadQuery, 480f, buffer);
    }
    else {
      buffer.AddRect(520f, 80f, 400f, 380f, 1.5f, RenderCommand.Color(38, 52, 70));
    }
  }

  public GameMetrics GetMetrics() {
    var mainStats = _mainWorld.GetStatistics();
    var previewStats = _previewWorld?.GetStatistics() ?? default;
    var state = ReadState(_mainWorld);
    var status = state.ReceptorsTotal > 0 && state.ReceptorsPowered >= state.ReceptorsTotal
      ? "Won"
      : "Playing";
    return new GameMetrics {
      EntityCount = (int)(mainStats.EntityCount + previewStats.EntityCount),
      ArchetypeCount = mainStats.ArchetypeCount + previewStats.ArchetypeCount,
      ChunkCount = mainStats.ChunkCount + previewStats.ChunkCount,
      LastSnapshotBytes = _lastSnapshotBytes,
      Score = state.ReceptorsPowered * 100,
      Status = status,
      Detail =
        $"Receptors {state.ReceptorsPowered}/{state.ReceptorsTotal} | Clones {state.CloneCount} | Preview WorldId: {state.LastTargetWorldId}"
    };
  }

  public void Dispose() {
    if (_disposed) {
      return;
    }

    _disposed = true;
    _previewWorld?.Dispose();
    _mainWorld.Dispose();
  }

  public bool VerifyClonedWorldLinksBelongToTargetWorld() {
    if (_previewWorld is null ||
        _previewNodeReadQuery is null) {
      return false;
    }

    Span<Entity> nodes = stackalloc Entity[32];
    var nodeCount = CollectEntities(_previewNodeReadQuery, nodes);
    var targetWorldId = _previewWorld.Id;
    var verifiedLinks = 0;

    using var read = _previewWorld.Read();
    for (var i = 0; i < nodeCount; i++) {
      var entity = nodes[i];
      if (read.Has<RelayLink>(entity)) {
        var target = read.Get<RelayLink>(entity).Target;
        if (target != default) {
          if (target.WorldId != targetWorldId) {
            return false;
          }

          verifiedLinks++;
        }
      }

      if (read.Has<PortalExit>(entity)) {
        var linked = read.Get<PortalExit>(entity).LinkedPortal;
        if (linked != default) {
          if (linked.WorldId != targetWorldId) {
            return false;
          }

          verifiedLinks++;
        }
      }
    }

    return verifiedLinks > 0;
  }

  private static RelayBoardState ReadState(World world) {
    using var read = world.Read();
    return read.Resource<RelayBoardState>();
  }

  private void SeedStarterCircuit() {
    var emitter = CreateNode(90f, 150f, NODE_KIND_EMITTER);
    var relayA = CreateNode(210f, 150f, NODE_KIND_RELAY);
    var portalIn = CreateNode(210f, 340f, NODE_KIND_PORTAL);
    var portalOut = CreateNode(340f, 200f, NODE_KIND_PORTAL);
    var receptor1 = CreateNode(410f, 140f, NODE_KIND_RECEPTOR);
    var receptor2 = CreateNode(410f, 340f, NODE_KIND_RECEPTOR);

    _mainWorld.Add(emitter, new RelayLink(relayA));
    _mainWorld.Add(relayA, new RelayLink(portalIn));
    _mainWorld.Add(portalIn, new PortalExit(portalOut));
    _mainWorld.Add(portalOut, new RelayLink(receptor1));
    _mainWorld.Add(receptor2, new RelayLink(default));

    _mainWorld.SetResource(new RelayBoardState {
      Level = 1,
      ReceptorsTotal = 2,
      ReceptorsPowered = 1,
      CloneCount = 0,
      HighlightedSource = default
    });
  }

  private Entity CreateNode(float x, float y, int kind) {
    var e = _mainWorld.Create();
    _mainWorld.Add<RelayNodeTag>(e);
    _mainWorld.Add(e, new RelayNode(x, y, kind, kind == NODE_KIND_EMITTER ? 3 : 0));
    return e;
  }

  private void HandleNodeSelection(float pointerX, float pointerY) {
    var state = ReadState(_mainWorld);
    var hit = FindNodeNear(_mainWorld, _mainNodeQuery, pointerX, pointerY);
    if (hit == default) {
      state.HighlightedSource = default;
      _mainWorld.SetResource(in state);
      return;
    }

    if (state.HighlightedSource == default ||
        state.HighlightedSource == hit) {
      state.HighlightedSource = hit;
      _mainWorld.SetResource(in state);
      return;
    }

    using (var write = _mainWorld.Write()) {
      var source = state.HighlightedSource;
      var srcNode = write.Get<RelayNode>(source);
      var dstNode = write.Get<RelayNode>(hit);
      if (srcNode.Kind == NODE_KIND_PORTAL &&
          dstNode.Kind == NODE_KIND_PORTAL &&
          write.Has<PortalExit>(source)) {
        write.Set(source, new PortalExit(hit));
      }
      else if (write.Has<RelayLink>(source)) {
        write.Set(source, new RelayLink(hit));
      }
      else {
        state.HighlightedSource = hit;
        _mainWorld.SetResource(in state);
        return;
      }
    }

    if (!HasRelayLink(_mainWorld, state.HighlightedSource)) {
      _mainWorld.Add(_mainWorld.Read().Has<RelayLink>(state.HighlightedSource) ? default : state.HighlightedSource,
        new RelayLink(hit));
    }

    state.HighlightedSource = default;
    _mainWorld.SetResource(in state);
  }

  private static bool HasRelayLink(World world, Entity e) {
    if (e == default) {
      return true;
    }

    using var read = world.Read();
    return read.Has<RelayLink>(e) || read.Has<PortalExit>(e);
  }

  private static Entity FindNodeNear(World world, PreparedQuery query, float x, float y) {
    _ = world;
    using var read = query.Write();
    foreach (var chunk in read) {
      var entities = chunk.Entities;
      var nodes = chunk.Read<RelayNode>();
      for (var i = 0; i < entities.Length; i++) {
        var dx = nodes[i].X - x;
        var dy = nodes[i].Y - y;
        if (dx * dx + dy * dy <= 24f * 24f) {
          return entities[i];
        }
      }
    }

    return default;
  }

  private static int CollectEntities(PreparedQuery readQuery, Span<Entity> dest) {
    var count = 0;
    using var read = readQuery.Read();
    foreach (var chunk in read) {
      var entities = chunk.Entities;
      for (var i = 0; i < entities.Length && count < dest.Length; i++) dest[count++] = entities[i];
    }

    return count;
  }

  private static void PropagateCircuit(World world, PreparedQuery nodeWriteQuery, PreparedQuery nodeReadQuery) {
    var (receptorsTotal, receptorsPowered) = DecayAndCountNodes(nodeWriteQuery);

    Span<(Entity Entity, bool Powered)> snapshot = stackalloc (Entity, bool)[32];
    var count = CollectPoweredStates(nodeReadQuery, snapshot);

    Span<Entity> nextTargets = stackalloc Entity[32];
    var pulseCount = CollectPulseTargets(world, snapshot[..count], nextTargets);

    using (var write = world.Write()) {
      for (var i = 0; i < pulseCount; i++) {
        var target = nextTargets[i];
        if (!write.Has<RelayNode>(target)) {
          continue;
        }

        var node = write.Get<RelayNode>(target);
        node.PoweredTicks = 3;
        write.Set(target, in node);
      }
    }

    var state = ReadState(world);
    state.ReceptorsTotal = receptorsTotal;
    state.ReceptorsPowered = receptorsPowered;
    world.SetResource(in state);
  }

  private static (int Total, int Powered) DecayAndCountNodes(PreparedQuery nodeWriteQuery) {
    var receptorsTotal = 0;
    var receptorsPowered = 0;
    using var write = nodeWriteQuery.Write();
    foreach (var chunk in write) {
      var nodes = chunk.Write<RelayNode>();
      for (var i = 0; i < nodes.Length; i++) {
        ref var node = ref nodes[i];
        if (node.Kind == NODE_KIND_EMITTER) {
          node.PoweredTicks = 3;
        }
        else if (node.PoweredTicks > 0) {
          node.PoweredTicks--;
        }

        if (node.Kind == NODE_KIND_RECEPTOR) {
          receptorsTotal++;
          if (node.PoweredTicks > 0) {
            receptorsPowered++;
          }
        }
      }
    }

    return (receptorsTotal, receptorsPowered);
  }

  private static int CollectPoweredStates(PreparedQuery nodeReadQuery, Span<(Entity Entity, bool Powered)> dest) {
    var count = 0;
    using var read = nodeReadQuery.Read();
    foreach (var chunk in read) {
      var entities = chunk.Entities;
      var nodes = chunk.Read<RelayNode>();
      for (var i = 0; i < entities.Length && count < dest.Length; i++)
        dest[count++] = (entities[i], nodes[i].PoweredTicks > 0);
    }

    return count;
  }

  private static int CollectPulseTargets(World world, ReadOnlySpan<(Entity Entity, bool Powered)> nodes,
    Span<Entity> nextTargets) {
    var pulseCount = 0;
    using var read = world.Read();
    for (var i = 0; i < nodes.Length; i++) {
      if (!nodes[i].Powered) {
        continue;
      }

      if (read.Has<RelayLink>(nodes[i].Entity) &&
          pulseCount < nextTargets.Length) {
        var target = read.Get<RelayLink>(nodes[i].Entity).Target;
        if (target != default) {
          nextTargets[pulseCount++] = target;
        }
      }

      if (read.Has<PortalExit>(nodes[i].Entity) &&
          pulseCount < nextTargets.Length) {
        var linked = read.Get<PortalExit>(nodes[i].Entity).LinkedPortal;
        if (linked != default) {
          nextTargets[pulseCount++] = linked;
        }
      }
    }

    return pulseCount;
  }

  private byte[] CaptureMainSnapshot() {
    var writer = new ArrayBufferWriter<byte>(2048);
    WorldSnapshot.Write(_mainWorld, writer, new SnapshotOptions { IncludeResources = true });
    return writer.WrittenSpan.ToArray();
  }

  private void CloneSectorToPreviewWorld() {
    var bytes = CaptureMainSnapshot();
    _lastSnapshotBytes = bytes.Length;

    var preview = _runtime.CreateWorld();
    WorldSnapshot.Read(preview, bytes, new SnapshotOptions {
      IncludeResources = true,
      EntityRemapper = _remapper
    });

    _previewWorld?.Dispose();
    _previewWorld = preview;
    _previewNodeQuery = _previewWorld.Query().All<RelayNodeTag>().Write<RelayNode>().Prepare();
    _previewNodeReadQuery = _previewWorld.Query().All<RelayNodeTag>().Read<RelayNode>().Prepare();

    var state = ReadState(_mainWorld);
    state.CloneCount++;
    state.LastSourceWorldId = _mainWorld.Id;
    state.LastTargetWorldId = preview.Id;
    _mainWorld.SetResource(in state);
  }

  private void RestoreBlueprint(byte[] bytes) {
    _lastSnapshotBytes = bytes.Length;
    _previewWorld?.Dispose();
    _previewWorld = _runtime.CreateWorld();
    WorldSnapshot.Read(_previewWorld, bytes, new SnapshotOptions {
      IncludeResources = true,
      EntityRemapper = _remapper
    });
    _previewNodeQuery = _previewWorld.Query().All<RelayNodeTag>().Write<RelayNode>().Prepare();
    _previewNodeReadQuery = _previewWorld.Query().All<RelayNodeTag>().Read<RelayNode>().Prepare();
  }

  private static void DrawCircuit(World world, PreparedQuery readQuery, float offsetX, RenderBuffer buffer) {
    Span<(Entity Entity, RelayNode Node)> items = stackalloc (Entity, RelayNode)[32];
    var count = 0;
    using (var q = readQuery.Read()) {
      foreach (var chunk in q) {
        var entities = chunk.Entities;
        var nodes = chunk.Read<RelayNode>();
        for (var i = 0; i < entities.Length && count < items.Length; i++) items[count++] = (entities[i], nodes[i]);
      }
    }

    var state = ReadState(world);
    using var read = world.Read();
    for (var i = 0; i < count; i++) {
      var (entity, node) = items[i];
      var nx = node.X + offsetX;
      var ny = node.Y;

      if (read.Has<RelayLink>(entity)) {
        var target = read.Get<RelayLink>(entity).Target;
        if (target != default &&
            read.Has<RelayNode>(target)) {
          var dst = read.Get<RelayNode>(target);
          var lineColor = node.PoweredTicks > 0
            ? RenderCommand.Color(56, 189, 248)
            : RenderCommand.Color(71, 85, 105);
          buffer.AddLine(nx, ny, dst.X + offsetX, dst.Y, 2.5f, lineColor);
        }
      }

      if (read.Has<PortalExit>(entity)) {
        var portal = read.Get<PortalExit>(entity).LinkedPortal;
        if (portal != default &&
            read.Has<RelayNode>(portal)) {
          var dst = read.Get<RelayNode>(portal);
          buffer.AddLine(nx, ny, dst.X + offsetX, dst.Y, 2f, RenderCommand.Color(168, 85, 247));
        }
      }

      var fill = node.Kind switch {
        NODE_KIND_EMITTER => RenderCommand.Color(250, 204, 21),
        NODE_KIND_RECEPTOR => node.PoweredTicks > 0
          ? RenderCommand.Color(16, 185, 129)
          : RenderCommand.Color(100, 116, 139),
        NODE_KIND_PORTAL => RenderCommand.Color(168, 85, 247),
        var _ => node.PoweredTicks > 0 ? RenderCommand.Color(56, 189, 248) : RenderCommand.Color(71, 85, 105)
      };
      buffer.AddFilledCircle(nx, ny, 16f, fill);
      if (state.HighlightedSource == entity) {
        buffer.AddCircle(nx, ny, 22f, 2f, RenderCommand.Color(255, 255, 255));
      }
    }
  }
}
