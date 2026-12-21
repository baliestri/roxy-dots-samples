struct LightUniforms {
  lightViewProj: mat4x4<f32>,
  time: f32,
  _pad0: f32,
  _pad1: f32,
  _pad2: f32,
};

@group(0) @binding(0) var<uniform> light: LightUniforms;

@vertex
fn vs_terrain(
  @location(0) pos: vec3<f32>,
) -> @builtin(position) vec4<f32> {
  return light.lightViewProj * vec4<f32>(pos, 1.0);
}

@vertex
fn vs_instanced(
  @location(0) localPos: vec3<f32>,
  @location(3) instPosYaw: vec4<f32>,
  @location(4) instScaleTint: vec4<f32>,
  @location(5) instMeta: vec4<u32>,
) -> @builtin(position) vec4<f32> {
  let c = cos(instPosYaw.w);
  let s = sin(instPosYaw.w);
  var p = localPos * instScaleTint.xyz;
  if ((instMeta.w & 2u) != 0u) {
    p.x += sin(light.time * 2.1 + instPosYaw.x * 0.5) * 0.05 * max(0.0, localPos.y);
  }
  let worldPos = vec3<f32>(
    instPosYaw.x + p.x * c + p.z * s,
    instPosYaw.y + p.y,
    instPosYaw.z - p.x * s + p.z * c,
  );
  return light.lightViewProj * vec4<f32>(worldPos, 1.0);
}
