// Turns and places one box per walker. The README of this sample has the commands that compile it.

float4x4 ViewProjection;

struct Input {
  float4 Position : POSITION0;
  float3 Normal : NORMAL0;
  // X, Z, and the sine and cosine of the angle: the Pose component as it is in memory.
  float4 Pose : TEXCOORD1;
};

struct Output {
  float4 Position : POSITION0;
  float3 Normal : TEXCOORD0;
};

float3 Turn(float3 value, float4 pose) {
  return float3(value.x * pose.w + value.z * pose.z, value.y, value.z * pose.w - value.x * pose.z);
}

Output Vertex(Input input) {
  Output output;
  float3 position = Turn(input.Position.xyz, input.Pose) + float3(input.Pose.x, 0, input.Pose.y);
  output.Position = mul(float4(position, 1), ViewProjection);
  output.Normal = Turn(input.Normal, input.Pose);
  return output;
}

float4 Pixel(float3 normal : TEXCOORD0) : COLOR0 {
  float light = 0.35 + 0.65 * saturate(dot(normalize(normal), normalize(float3(0.3, 1, 0.6))));
  return float4(float3(0.95, 0.55, 0.25) * light, 1);
}

technique Crowd {
  pass {
    VertexShader = compile vs_3_0 Vertex();
    PixelShader = compile ps_3_0 Pixel();
  }
}
