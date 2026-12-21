struct FrameUniforms {
  viewProj: mat4x4<f32>,
  lightViewProj: mat4x4<f32>,
  cameraPos: vec4<f32>,
  env0: vec4<f32>,
  env1: vec4<f32>,
  env2: vec4<f32>,
  env3: vec4<f32>,
  env4: vec4<f32>,
};

@group(0) @binding(0) var<uniform> frame: FrameUniforms;

struct VsOut {
  @builtin(position) clipPos: vec4<f32>,
  @location(0) @interpolate(flat) pickingId: u32,
};

@vertex
fn vs_main(
  @location(0) localPos: vec3<f32>,
  @location(3) instPosYaw: vec4<f32>,
  @location(4) instScaleTint: vec4<f32>,
  @location(5) instMeta: vec4<u32>,
) -> VsOut {
  let c = cos(instPosYaw.w);
  let s = sin(instPosYaw.w);
  let p = localPos * instScaleTint.xyz;
  let worldPos = vec3<f32>(
    instPosYaw.x + p.x * c + p.z * s,
    instPosYaw.y + p.y,
    instPosYaw.z - p.x * s + p.z * c,
  );

  var out: VsOut;
  out.clipPos = frame.viewProj * vec4<f32>(worldPos, 1.0);
  out.pickingId = instMeta.z;
  return out;
}

@fragment
fn fs_main(in: VsOut) -> @location(0) u32 {
  return in.pickingId;
}
