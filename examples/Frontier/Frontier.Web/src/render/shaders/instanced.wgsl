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
@group(0) @binding(1) var shadowMap: texture_depth_2d;
@group(0) @binding(2) var shadowSampler: sampler_comparison;

struct VsOut {
  @builtin(position) clipPos: vec4<f32>,
  @location(0) worldPos: vec3<f32>,
  @location(1) normal: vec3<f32>,
  @location(2) color: vec3<f32>,
  @location(3) shadowPos: vec4<f32>,
  @location(4) @interpolate(flat) flags: u32,
};

fn unpack_rgba(packed: u32) -> vec4<f32> {
  return vec4<f32>(
    f32((packed >> 24u) & 0xffu) / 255.0,
    f32((packed >> 16u) & 0xffu) / 255.0,
    f32((packed >> 8u) & 0xffu) / 255.0,
    f32(packed & 0xffu) / 255.0,
  );
}

@vertex
fn vs_main(
  @location(0) localPos: vec3<f32>,
  @location(1) localNormal: vec3<f32>,
  @location(2) localShade: f32,
  @location(3) instPosYaw: vec4<f32>,
  @location(4) instScaleTint: vec4<f32>,
  @location(5) instMeta: vec4<u32>,
) -> VsOut {
  let c = cos(instPosYaw.w);
  let s = sin(instPosYaw.w);

  var p = localPos * instScaleTint.xyz;
  if ((instMeta.w & 2u) != 0u) {
    p.x += sin(frame.env0.y * 2.1 + instPosYaw.x * 0.5) * 0.05 * max(0.0, localPos.y);
  }

  let worldPos = vec3<f32>(
    instPosYaw.x + p.x * c + p.z * s,
    instPosYaw.y + p.y,
    instPosYaw.z - p.x * s + p.z * c,
  );
  let worldNormal = normalize(vec3<f32>(
    localNormal.x * c + localNormal.z * s,
    localNormal.y,
    -localNormal.x * s + localNormal.z * c,
  ));

  let tintBits = bitcast<u32>(instScaleTint.w);
  var out: VsOut;
  out.clipPos = frame.viewProj * vec4<f32>(worldPos, 1.0);
  out.worldPos = worldPos;
  out.normal = worldNormal;
  out.color = unpack_rgba(tintBits).rgb * localShade;
  out.shadowPos = frame.lightViewProj * vec4<f32>(worldPos, 1.0);
  out.flags = instMeta.w;
  return out;
}

@fragment
fn fs_main(in: VsOut) -> @location(0) vec4<f32> {
  if ((in.flags & 8u) != 0u) {
    let pulse = 0.5 + 0.14 * sin(frame.env0.y * 5.0);
    return vec4<f32>(0.22, 0.92, 0.45, pulse);
  }
  if ((in.flags & 16u) != 0u) {
    let pulse = 0.5 + 0.14 * sin(frame.env0.y * 6.0);
    return vec4<f32>(0.95, 0.25, 0.25, pulse);
  }

  let sunDir = normalize(frame.env1.xyz);
  let ndl = max(dot(in.normal, sunDir), 0.0);

  let proj = in.shadowPos.xyz / max(in.shadowPos.w, 0.0001);
  let uv = vec2<f32>(proj.x * 0.5 + 0.5, -proj.y * 0.5 + 0.5);
  let inBounds = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
  let shadow = textureSampleCompare(shadowMap, shadowSampler, clamp(uv, vec2<f32>(0.0), vec2<f32>(1.0)), proj.z - 0.0018);
  let shadowFactor = mix(1.0, shadow, inBounds);

  var lit = in.color * (frame.env3.rgb * frame.env2.w + frame.env2.rgb * frame.env1.w * ndl * shadowFactor);
  if ((in.flags & 4u) != 0u) {
    lit = mix(lit, vec3<f32>(0.95, 0.78, 0.42), 0.22);
  }
  if ((in.flags & 1u) != 0u) {
    lit = mix(lit, vec3<f32>(1.0, 0.88, 0.35), 0.42);
  }

  let dist = length(in.worldPos - frame.cameraPos.xyz);
  let fog = 1.0 - exp(-dist * frame.env0.w);
  let finalColor = mix(lit, frame.env4.rgb, clamp(fog, 0.0, 0.85));
  return vec4<f32>(finalColor, 1.0);
}
