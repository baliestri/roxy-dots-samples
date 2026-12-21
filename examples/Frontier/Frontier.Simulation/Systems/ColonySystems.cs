// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Frontier.Simulation.Components;
using Frontier.Simulation.Generation;

namespace Frontier.Simulation.Systems;

[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
public static partial class ColonySystems {
  [System]
  [Parallel]
  [WithAll<ColonistTag>]
  [StructLayout(LayoutKind.Auto)]
  public readonly partial struct NeedsDecaySystem : ISystem {
    public void Execute(ref ColonistNeeds needs, in ColonistTask task, [Resource] in SimulationClock clock) {
      var dt = clock.StepDt;
      if (task.State == TaskState.Resting) {
        needs.Energy = MathF.Min(1f, needs.Energy + dt * 0.18f);
        needs.Hunger = MathF.Min(1f, needs.Hunger + dt * 0.08f);
      }
      else {
        needs.Energy = MathF.Max(0f, needs.Energy - dt * 0.015f);
        needs.Hunger = MathF.Max(0f, needs.Hunger - dt * 0.01f);
      }
    }
  }

  public sealed class ColonyTaskDirector(Roxy.Entities.World world, TerrainGrid terrain, CommandBuffer commands) {
    private readonly PreparedQuery _colonistQuery = world.Query()
      .All<ColonistTag>()
      .Read<WorldPose>()
      .Read<ColonistProfile>()
      .Read<ColonistNeeds>()
      .Write<ColonistTask>()
      .Write<CarryLoad>()
      .Prepare();

    private readonly PreparedQuery _movementQuery = world.Query()
      .All<ColonistTag>()
      .Read<ColonistTask>()
      .Write<WorldPose>()
      .Write<MoveVelocity>()
      .Prepare();

    private readonly PreparedQuery _nodeQuery = world.Query()
      .All<ResourceNode>()
      .None<NodeDepleted>()
      .Read<WorldPose>()
      .Read<ResourceNode>()
      .Prepare();

    private readonly List<(Entity Entity, float X, float Z, ResourceKind Kind, int Remaining)> _nodes = new(256);
    private readonly List<(Entity Target, int Requested)> _pendingHarvests = new(32);

    public void Run(float dt) {
      ColonyStockpile stockpile;
      using (var read = world.Read()) {
        stockpile = read.Resource<ColonyStockpile>();
      }

      SnapshotAvailableNodes();
      _pendingHarvests.Clear();
      UpdateColonists(dt, ref stockpile);
      ApplyPendingHarvests();
      world.SetResource(in stockpile);
    }

    public void StepMovement(float dt) {
      using var write = _movementQuery.Write();
      foreach (var chunk in write) {
        var poses = chunk.Write<WorldPose>();
        var tasks = chunk.Read<ColonistTask>();
        var vels = chunk.Write<MoveVelocity>();

        for (var i = 0; i < poses.Length; i++) StepColonistMotion(ref poses[i], ref vels[i], in tasks[i], dt);
      }
    }

    private void SnapshotAvailableNodes() {
      _nodes.Clear();
      using var nodeRead = _nodeQuery.Read();
      foreach (var chunk in nodeRead) {
        var entities = chunk.Entities;
        var poses = chunk.Read<WorldPose>();
        var nodes = chunk.Read<ResourceNode>();
        for (var i = 0; i < entities.Length; i++)
          if (nodes[i].Remaining > 0) {
            _nodes.Add((entities[i], poses[i].X, poses[i].Z, nodes[i].Kind, nodes[i].Remaining));
          }
      }
    }

    private void UpdateColonists(float dt, ref ColonyStockpile stockpile) {
      using var write = _colonistQuery.Write();
      foreach (var chunk in write) {
        var poses = chunk.Read<WorldPose>();
        var profiles = chunk.Read<ColonistProfile>();
        var needs = chunk.Read<ColonistNeeds>();
        var tasks = chunk.Write<ColonistTask>();
        var loads = chunk.Write<CarryLoad>();

        for (var i = 0; i < poses.Length; i++)
          StepColonistTask(ref tasks[i], ref loads[i], in profiles[i], in needs[i], in poses[i], ref stockpile, dt);
      }
    }

    private void StepColonistTask(
      ref ColonistTask task,
      ref CarryLoad load,
      in ColonistProfile profile,
      in ColonistNeeds needs,
      in WorldPose pose,
      ref ColonyStockpile stockpile,
      float dt) {
      switch (task.State) {
        case TaskState.Idle:
          AssignNextTask(ref task, in load, in profile, in needs, in pose, in stockpile);
          break;

        case TaskState.MovingToNode:
        {
          var dx = task.TargetX - pose.X;
          var dz = task.TargetZ - pose.Z;
          if (dx * dx + dz * dz <= 2.25f) {
            task.State = TaskState.Gathering;
            task.Progress = 0f;
          }

          break;
        }

        case TaskState.Gathering:
          task.Progress += dt;
          if (task.Progress >= 1.6f) {
            CollectFromTarget(ref task, ref load, in stockpile);
          }

          break;

        case TaskState.ReturningToCamp:
        {
          var dx = stockpile.CampX - pose.X;
          var dz = stockpile.CampZ - pose.Z;
          if (dx * dx + dz * dz <= 4f) {
            DepositLoad(ref load, ref stockpile);
            task.State = needs.Energy < 0.25f ? TaskState.Resting : TaskState.Idle;
            task.Progress = 0f;
          }

          break;
        }

        case TaskState.Resting:
          if (needs.Energy >= 0.9f) {
            task.State = TaskState.Idle;
            task.Progress = 0f;
          }

          break;
      }
    }

    private void StepColonistMotion(ref WorldPose pose, ref MoveVelocity vel, in ColonistTask task, float dt) {
      if (task.State is not (TaskState.MovingToNode or TaskState.ReturningToCamp)) {
        vel.Vx = 0f;
        vel.Vz = 0f;
        return;
      }

      var dx = task.TargetX - pose.X;
      var dz = task.TargetZ - pose.Z;
      var dist = MathF.Sqrt(dx * dx + dz * dz);
      if (dist <= 0.1f) {
        return;
      }

      var dirX = dx / dist;
      var dirZ = dz / dist;
      vel.Vx = dirX * vel.Speed;
      vel.Vz = dirZ * vel.Speed;

      var nextX = pose.X + vel.Vx * dt;
      var nextZ = pose.Z + vel.Vz * dt;
      if (terrain.IsWalkable(nextX, nextZ)) {
        pose.X = nextX;
        pose.Z = nextZ;
      }
      else if (terrain.IsWalkable(nextX, pose.Z)) {
        pose.X = nextX;
      }
      else if (terrain.IsWalkable(pose.X, nextZ)) {
        pose.Z = nextZ;
      }

      pose.Y = terrain.SampleHeight(pose.X, pose.Z);
      pose.Yaw = MathF.Atan2(dirX, dirZ);
    }

    private void AssignNextTask(
      ref ColonistTask task,
      in CarryLoad load,
      in ColonistProfile profile,
      in ColonistNeeds needs,
      in WorldPose pose,
      in ColonyStockpile stockpile) {
      if (load.Amount > 0) {
        task.State = TaskState.ReturningToCamp;
        task.TargetX = stockpile.CampX;
        task.TargetZ = stockpile.CampZ;
        return;
      }

      if (needs.Energy < 0.2f) {
        task.State = TaskState.Resting;
        task.TargetX = stockpile.CampX;
        task.TargetZ = stockpile.CampZ;
        return;
      }

      var preferred = profile.Occupation switch {
        OccupationKind.Woodcutter => ResourceKind.Wood,
        OccupationKind.Miner => ResourceKind.Stone,
        var _ => ResourceKind.Food
      };

      var bestIndex = FindNearestNode(pose.X, pose.Z, preferred);
      if (bestIndex < 0) {
        bestIndex = FindNearestNode(pose.X, pose.Z, ResourceKind.None);
      }

      if (bestIndex >= 0) {
        var target = _nodes[bestIndex];
        task.State = TaskState.MovingToNode;
        task.TargetEntity = target.Entity;
        task.TargetX = target.X;
        task.TargetZ = target.Z;
        task.Progress = 0f;
      }
    }

    private int FindNearestNode(float x, float z, ResourceKind kindFilter) {
      var bestIdx = -1;
      var bestDist = float.MaxValue;
      for (var i = 0; i < _nodes.Count; i++) {
        if (kindFilter != ResourceKind.None &&
            _nodes[i].Kind != kindFilter) {
          continue;
        }

        var dx = _nodes[i].X - x;
        var dz = _nodes[i].Z - z;
        var d2 = dx * dx + dz * dz;
        if (d2 < bestDist) {
          bestDist = d2;
          bestIdx = i;
        }
      }

      return bestIdx;
    }

    private void CollectFromTarget(ref ColonistTask task, ref CarryLoad load, in ColonyStockpile stockpile) {
      var idx = FindNodeIndex(task.TargetEntity);
      if (idx < 0 ||
          _nodes[idx].Remaining <= 0) {
        task.State = TaskState.Idle;
        task.Progress = 0f;
        return;
      }

      var nodeEntry = _nodes[idx];
      var taken = Math.Min(load.MaxCarry - load.Amount, nodeEntry.Remaining);
      _nodes[idx] = nodeEntry with { Remaining = nodeEntry.Remaining - taken };
      load.Kind = nodeEntry.Kind;
      load.Amount += taken;
      _pendingHarvests.Add((task.TargetEntity, taken));

      task.State = TaskState.ReturningToCamp;
      task.TargetX = stockpile.CampX;
      task.TargetZ = stockpile.CampZ;
      task.Progress = 0f;
    }

    private int FindNodeIndex(Entity entity) {
      for (var i = 0; i < _nodes.Count; i++)
        if (_nodes[i].Entity == entity) {
          return i;
        }

      return -1;
    }

    private void ApplyPendingHarvests() {
      if (_pendingHarvests.Count == 0) {
        return;
      }

      using var write = world.Write();
      foreach (var (target, taken) in _pendingHarvests) {
        if (!world.Exists(target) ||
            !write.Has<ResourceNode>(target) ||
            write.IsEnabled<NodeDepleted>(target)) {
          continue;
        }

        ref var node = ref write.Get<ResourceNode>(target);
        node.Remaining = Math.Max(0, node.Remaining - taken);
        if (node.Remaining <= 0) {
          node.RegenTimer = node.RegenCooldown;
          commands.SetEnabled<NodeDepleted>(target, true);
        }
      }
    }

    private static void DepositLoad(ref CarryLoad load, ref ColonyStockpile stockpile) {
      switch (load.Kind) {
        case ResourceKind.Wood:
          stockpile.Wood += load.Amount;
          break;
        case ResourceKind.Stone:
          stockpile.Stone += load.Amount;
          break;
        case ResourceKind.Food:
          stockpile.Food += load.Amount;
          break;
      }

      load.Amount = 0;
      load.Kind = ResourceKind.None;
    }
  }
}
