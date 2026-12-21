// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Buffers;
using System.Buffers.Binary;
using Frontier.Simulation.Components;
using Frontier.Simulation.Generation;
using Roxy.Entities.Serialization;

namespace Frontier.Simulation.Persistence;

public static class FrontierSaveCodec {
  private const uint FORMAT_VERSION = 2u;
  private const int HEADER_SIZE = 36;

  private static ReadOnlySpan<byte> Magic => "FRONTIER"u8;

  public static void Encode(Roxy.Entities.World world, IBufferWriter<byte> output) {
    ArgumentNullException.ThrowIfNull(world);
    ArgumentNullException.ThrowIfNull(output);

    IslandMetadata island;
    SimulationClock clock;
    ColonyStockpile stockpile;
    using (var read = world.Read()) {
      island = read.Resource<IslandMetadata>();
      clock = read.Resource<SimulationClock>();
      stockpile = read.Resource<ColonyStockpile>();
    }

    var buildingCount = CountBuildings(world);
    var snapshotBuffer = new ArrayBufferWriter<byte>(16384);
    WorldSnapshot.Write(world, snapshotBuffer, new SnapshotOptions { IncludeResources = true });

    var snapshotSpan = snapshotBuffer.WrittenSpan;
    var headerSpan = output.GetSpan(HEADER_SIZE);
    Magic.CopyTo(headerSpan);
    BinaryPrimitives.WriteUInt32LittleEndian(headerSpan[8..12], FORMAT_VERSION);
    BinaryPrimitives.WriteUInt32LittleEndian(headerSpan[12..16], island.Seed);
    BinaryPrimitives.WriteInt32LittleEndian(headerSpan[16..20], clock.DayCount);
    BinaryPrimitives.WriteSingleLittleEndian(headerSpan[20..24], clock.TimeOfDay);
    BinaryPrimitives.WriteInt32LittleEndian(headerSpan[24..28], stockpile.ColonistCount);
    BinaryPrimitives.WriteInt32LittleEndian(headerSpan[28..32], buildingCount);
    BinaryPrimitives.WriteInt32LittleEndian(headerSpan[32..36], snapshotSpan.Length);
    output.Advance(HEADER_SIZE);

    output.Write(snapshotSpan);
  }

  public static bool TryDecode(
    ReadOnlySpan<byte> data,
    out SaveHeader header,
    out ReadOnlySpan<byte> snapshotPayload,
    out string error) {
    header = default;
    snapshotPayload = default;

    if (data.Length < HEADER_SIZE) {
      error = "Save file is too small to contain a valid FRONTIER header.";
      return false;
    }

    if (!data[..8].SequenceEqual(Magic)) {
      error = "Invalid save file signature (expected FRONTIER header).";
      return false;
    }

    var version = BinaryPrimitives.ReadUInt32LittleEndian(data[8..12]);
    if (version != FORMAT_VERSION) {
      error = $"Unsupported save format version {version} (expected {FORMAT_VERSION}).";
      return false;
    }

    var seed = BinaryPrimitives.ReadUInt32LittleEndian(data[12..16]);
    var dayCount = BinaryPrimitives.ReadInt32LittleEndian(data[16..20]);
    var timeOfDay = BinaryPrimitives.ReadSingleLittleEndian(data[20..24]);
    var colonists = BinaryPrimitives.ReadInt32LittleEndian(data[24..28]);
    var buildings = BinaryPrimitives.ReadInt32LittleEndian(data[28..32]);
    var snapshotLen = BinaryPrimitives.ReadInt32LittleEndian(data[32..36]);

    if (snapshotLen <= 0 ||
        snapshotLen > data.Length - HEADER_SIZE) {
      error = "Corrupted save payload length.";
      return false;
    }

    header = new SaveHeader(version, seed, dayCount, timeOfDay, colonists, buildings, snapshotLen);
    snapshotPayload = data.Slice(HEADER_SIZE, snapshotLen);
    error = string.Empty;
    return true;
  }

  private static int CountBuildings(Roxy.Entities.World world) {
    var count = 0;
    using var scope = world.Query().All<BuildingTag>().Prepare().Read();
    foreach (var chunk in scope) count += chunk.Entities.Length;

    return count;
  }
}
