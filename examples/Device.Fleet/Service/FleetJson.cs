// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Text.Json;
using System.Text.Json.Serialization;
using DeviceFleet.Fleet;

namespace DeviceFleet.Service;

/// <summary>Reads and writes the JSON of the API without reflection.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(DeviceReading[]))]
[JsonSerializable(typeof(FleetPublication))]
[JsonSerializable(typeof(DeviceReport))]
public sealed partial class FleetJson : JsonSerializerContext;
