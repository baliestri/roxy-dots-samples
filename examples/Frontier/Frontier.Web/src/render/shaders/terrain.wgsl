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
  @location(0) pos: vec3<f32>,
  @location(1) normal: vec3<f32>,
  @location(2) colorPacked: u32,
  @location(3) _mask: u32,
) -> VsOut {
  var out: VsOut;
  out.clipPos = frame.viewProj * vec4<f32>(pos, 1.0);
  out.worldPos = pos;
  out.normal = normalize(normal);
  out.color = unpack_rgba(colorPacked).rgb;
  out.shadowPos = frame.lightViewProj * vec4<f32>(pos, 1.0);
  return out;
}

@fragment
fn fs_main(in: VsOut) -> @location(0) vec4<f32> {
  let sunDir = normalize(frame.env1.xyz);
  let ndl = max(dot(in.normal, sunDir), 0.0);

  let proj = in.shadowPos.xyz / max(in.shadowPos.w, 0.0001);
  let uv = vec2<f32>(proj.x * 0.5 + 0.5, -proj.y * 0.5 + 0.5);
  let inBounds = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
  let shadow = textureSampleCompare(shadowMap, shadowSampler, clamp(uv, vec2<f32>(0.0), vec2<f32>(1.0)), proj.z - 0.0018);
  let shadowFactor = mix(1.0, shadow, inBounds);

  let grain = fract(sin(dot(floor(in.worldPos.xz * 2.5), vec2<f32>(12.9898, 78.233))) * 43758.5453) * 0.06 - 0.03;
  let albedo = clamp(in.color + grain, vec3<f32>(0.0), vec3<f32>(1.0));

  let lit = albedo * (frame.env3.rgb * frame.env2.w + frame.env2.rgb * frame.env1.w * ndl * shadowFactor);
  let dist = length(in.worldPos - frame.cameraPos.xyz);
  let fog = 1.0 - exp(-dist * frame.env0.w);
  let finalColor = mix(lit, frame.env4.rgb, clamp(fog, 0.0, 0.85));

  return vec4<f32>(finalColor, 1.0);
}
