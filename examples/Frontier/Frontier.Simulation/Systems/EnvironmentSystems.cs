// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using Frontier.Simulation.Components;
using Frontier.Simulation.Generation;
using Frontier.Simulation.World;

namespace Frontier.Simulation.Systems;

[SuppressMessage("ReSharper", "MemberCanBePrivate.Global",
  Justification = "Execute is the generated system kernel contract.")]
public static partial class EnvironmentSystems {
  public static void AdvanceClockAndWeather(Roxy.Entities.World world) {
    SimulationClock clock;
    WeatherState weather;
    IslandMetadata island;
    using (var read = world.Read()) {
      clock = read.Resource<SimulationClock>();
      weather = read.Resource<WeatherState>();
      island = read.Resource<IslandMetadata>();
    }

    clock.Tick++;
    clock.ElapsedSeconds += clock.StepDt;
    clock.TimeOfDay += clock.StepDt / FrontierWorldFactory.DAY_LENGTH_SECONDS;
    if (clock.TimeOfDay >= 1f) {
      clock.TimeOfDay -= 1f;
      clock.DayCount++;
    }

    var dayWave = MathF.Sin((clock.TimeOfDay - 0.25f) * MathF.Tau);
    var weatherNoise = Noise2D.Fbm(clock.ElapsedSeconds * 0.03f, 11.7f, island.Seed + 419u, 2);
    weather.TemperatureC = 17f + dayWave * 6.5f + (weatherNoise - 0.5f) * 4f;
    weather.CloudDensity = Math.Clamp(weatherNoise * 1.15f - 0.1f, 0f, 1f);
    weather.Condition = weather.CloudDensity switch {
      < 0.3f => WeatherCondition.Clear,
      < 0.55f => WeatherCondition.Breezy,
      < 0.8f => WeatherCondition.Overcast,
      var _ => WeatherCondition.Rain
    };
    var windAngle = weatherNoise * MathF.Tau;
    weather.WindX = MathF.Cos(windAngle);
    weather.WindZ = MathF.Sin(windAngle);

    world.SetResource(in clock);
    world.SetResource(in weather);
  }

  [System]
  [WithAll<NodeDepleted>]
  [StructLayout(LayoutKind.Auto)]
  public readonly partial struct ResourceRegenerationSystem : ISystem {
    public void Execute(Entity entity, ref ResourceNode node, [Resource] in SimulationClock clock,
      CommandBuffer commands) {
      node.RegenTimer -= clock.StepDt;
      if (node.RegenTimer <= 0f) {
        node.Remaining = node.MaxAmount;
        node.RegenTimer = 0f;
        commands.SetEnabled<NodeDepleted>(entity, false);
      }
    }
  }
}
