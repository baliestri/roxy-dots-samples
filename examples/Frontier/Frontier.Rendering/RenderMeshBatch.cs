// Copyright (c) Bruno Sales <me@baliestri.dev>. Licensed under the zlib/libpng License.
// See the LICENSE file in the repository root for full license text.

using System.Runtime.InteropServices;

namespace Frontier.Rendering;

[StructLayout(LayoutKind.Sequential)]
public struct RenderMeshBatch {
  public uint MeshId;
  public uint FirstInstance;
  public uint InstanceCount;
  public uint Reserved;
}
