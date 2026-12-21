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
  @location(0) worldPos: vec3<f32>,
};

@vertex
fn vs_main(@builtin(vertex_index) vid: u32) -> VsOut {
  let corners = array<vec2<f32>, 6>(
    vec2<f32>(-140.0, -140.0),
    vec2<f32>(-140.0, 140.0),
    vec2<f32>(140.0, -140.0),
    vec2<f32>(140.0, -140.0),
    vec2<f32>(-140.0, 140.0),
    vec2<f32>(140.0, 140.0),
  );
  let xz = corners[vid];
  let wave = sin(xz.x * 0.25 + frame.env0.y * 1.4) * 0.04 + cos(xz.y * 0.28 + frame.env0.y * 1.1) * 0.04;
  let worldPos = vec3<f32>(xz.x, frame.env0.z + wave, xz.y);

  var out: VsOut;
  out.clipPos = frame.viewProj * vec4<f32>(worldPos, 1.0);
  out.worldPos = worldPos;
  return out;
}

@fragment
fn fs_main(in: VsOut) -> @location(0) vec4<f32> {
  let nx = cos(in.worldPos.x * 0.35 + frame.env0.y * 1.7) * 0.08;
  let nz = sin(in.worldPos.z * 0.35 + frame.env0.y * 1.5) * 0.08;
  let normal = normalize(vec3<f32>(nx, 1.0, nz));

  let sunDir = normalize(frame.env1.xyz);
  let viewDir = normalize(frame.cameraPos.xyz - in.worldPos);
  let halfVec = normalize(sunDir + viewDir);
  let spec = pow(max(dot(normal, halfVec), 0.0), 48.0) * frame.env1.w;

  let baseWater = vec3<f32>(0.09, 0.28, 0.42) * (frame.env3.rgb * frame.env2.w + frame.env2.rgb * 0.55);
  let color = baseWater + frame.env2.rgb * spec * 0.45;
  let dist = length(in.worldPos - frame.cameraPos.xyz);
  let fog = 1.0 - exp(-dist * frame.env0.w);
  return vec4<f32>(mix(color, frame.env4.rgb, clamp(fog, 0.0, 0.85)), 0.78);
}
