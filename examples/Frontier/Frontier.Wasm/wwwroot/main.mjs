import { dotnet } from './_framework/dotnet.js';

const { getAssemblyExports, getConfig, runMain, exit, localHeapViewF32, localHeapViewU32 } = await dotnet.create();
const config = getConfig();
const exports = await getAssemblyExports(config.mainAssemblyName);
const bridge = exports.Frontier.Wasm.FrontierBridge;

bridge.Initialize(42);
for (let i = 0; i < 30; i++) {
  bridge.Step(1 / 60);
}

const instanceCount = bridge.GetInstanceCount();
const instanceAddr = bridge.GetInstanceBufferAddress();
const envAddr = bridge.GetEnvironmentStateAddress();
const hud = JSON.parse(bridge.GetHudSnapshotJson());

if (instanceCount < 12 || instanceAddr === 0 || envAddr === 0 || hud.colonists !== 12) {
  throw new Error(`Frontier WASM bridge verification failed (instances=${instanceCount}, colonists=${hud.colonists})`);
}

const f32 = localHeapViewF32();
const u32 = localHeapViewU32();
if (!Number.isFinite(f32[envAddr >>> 2]) || u32[(instanceAddr >>> 2) + 8] === 0) {
  throw new Error('Unexpected WASM linear memory layout.');
}

bridge.Shutdown();
const code = await runMain(config.mainAssemblyName, ['--smoke']);
exit(code);
