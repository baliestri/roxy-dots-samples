const LOGICAL_WIDTH = 960;
const LOGICAL_HEIGHT = 540;
const STRIDE_SLOTS = 9;

function rgbaCss(rgba) {
  const r = (rgba >>> 24) & 0xff;
  const g = (rgba >>> 16) & 0xff;
  const b = (rgba >>> 8) & 0xff;
  const a = (rgba & 0xff) / 255;
  return `rgba(${r},${g},${b},${a})`;
}

export function createCanvasRenderer(canvas) {
  const ctx = canvas.getContext('2d', { alpha: false });
  let lastDpr = 0;

  return function drawCommands(i32, f32, u32, byteAddress, count) {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    if (dpr !== lastDpr) {
      lastDpr = dpr;
      canvas.width = LOGICAL_WIDTH * dpr;
      canvas.height = LOGICAL_HEIGHT * dpr;
    }

    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, LOGICAL_WIDTH, LOGICAL_HEIGHT);
    if (byteAddress === 0 || count <= 0) {
      return;
    }

    const baseOffset = byteAddress >>> 2;
    for (let i = 0; i < count; i++) {
      const base = baseOffset + (i * STRIDE_SLOTS);
      const kind = i32[base];
      const x = f32[base + 1];
      const y = f32[base + 2];
      const w = f32[base + 3];
      const h = f32[base + 4];
      const angle = f32[base + 5];
      const thickness = f32[base + 6];
      const color = rgbaCss(u32[base + 7]);
      const aux = i32[base + 8];

      switch (kind) {
        case 0: // Rect
          ctx.strokeStyle = color;
          ctx.lineWidth = thickness;
          ctx.strokeRect(x, y, w, h);
          break;
        case 1: // FilledRect
          ctx.fillStyle = color;
          ctx.fillRect(x, y, w, h);
          break;
        case 2: // Circle
          ctx.beginPath();
          ctx.arc(x, y, w, 0, Math.PI * 2);
          ctx.strokeStyle = color;
          ctx.lineWidth = thickness;
          ctx.stroke();
          break;
        case 3: // FilledCircle
          ctx.beginPath();
          ctx.arc(x, y, w, 0, Math.PI * 2);
          ctx.fillStyle = color;
          ctx.fill();
          break;
        case 4: // Line
          ctx.beginPath();
          ctx.moveTo(x, y);
          ctx.lineTo(w, h);
          ctx.strokeStyle = color;
          ctx.lineWidth = thickness;
          ctx.stroke();
          break;
        case 5: // Ring
          ctx.beginPath();
          ctx.arc(x, y, w, -Math.PI * 0.5, -Math.PI * 0.5 + (Math.PI * 2 * Math.max(0, Math.min(1, h))));
          ctx.strokeStyle = color;
          ctx.lineWidth = thickness;
          ctx.stroke();
          break;
        case 6: { // Triangle
          const cos = Math.cos(angle);
          const sin = Math.sin(angle);
          const p1x = x + cos * w;
          const p1y = y + sin * w;
          const p2x = x + Math.cos(angle + 2.45) * w * 0.82;
          const p2y = y + Math.sin(angle + 2.45) * w * 0.82;
          const p3x = x + Math.cos(angle - 2.45) * w * 0.82;
          const p3y = y + Math.sin(angle - 2.45) * w * 0.82;
          ctx.beginPath();
          ctx.moveTo(p1x, p1y);
          ctx.lineTo(p2x, p2y);
          ctx.lineTo(p3x, p3y);
          ctx.closePath();
          if (aux !== 0) {
            ctx.fillStyle = color;
            ctx.fill();
          } else {
            ctx.strokeStyle = color;
            ctx.lineWidth = thickness;
            ctx.stroke();
          }
          break;
        }
      }
    }
  };
}
