import type { HudSnapshot } from '../render/types';

function formatClock(day: number, timeOfDay: number, weather: string, tempC: number): string {
  const totalMinutes = Math.floor(timeOfDay * 24 * 60) % (24 * 60);
  const hh = String(Math.floor(totalMinutes / 60)).padStart(2, '0');
  const mm = String(totalMinutes % 60).padStart(2, '0');
  return `Day ${day} · ${hh}:${mm} · ${weather} (${tempC.toFixed(1)}°C)`;
}

export class HudController {
  private readonly woodEl = document.getElementById('r-wood')!;
  private readonly stoneEl = document.getElementById('r-stone')!;
  private readonly foodEl = document.getElementById('r-food')!;
  private readonly popEl = document.getElementById('r-pop')!;
  private readonly clockEl = document.getElementById('r-clock')!;
  private readonly pauseBtn = document.getElementById('btn-pause')!;
  private readonly speedButtons = new Map<number, HTMLElement>([
    [1, document.getElementById('btn-1x')!],
    [2, document.getElementById('btn-2x')!],
    [4, document.getElementById('btn-4x')!],
  ]);
  private readonly selectedPanel = document.getElementById('selected-panel')!;
  private readonly selTitle = document.getElementById('sel-title')!;
  private readonly selSub = document.getElementById('sel-subtitle')!;
  private readonly selDetail = document.getElementById('sel-detail')!;

  constructor(onTogglePause: () => void, onSetSpeed: (speed: number) => void, onNewSeed: () => void) {
    this.pauseBtn.addEventListener('click', onTogglePause);
    for (const [speed, btn] of this.speedButtons) {
      btn.addEventListener('click', () => onSetSpeed(speed));
    }
    document.getElementById('btn-seed')?.addEventListener('click', onNewSeed);
  }

  update(hud: HudSnapshot): void {
    this.woodEl.textContent = String(hud.wood);
    this.stoneEl.textContent = String(hud.stone);
    this.foodEl.textContent = String(hud.food);
    this.popEl.textContent = String(hud.colonists);
    this.clockEl.textContent = formatClock(hud.day, hud.timeOfDay, hud.weather, hud.temperatureC);
    this.pauseBtn.textContent = hud.paused ? 'Resume' : 'Pause';
    this.pauseBtn.classList.toggle('active', hud.paused);

    for (const [speed, btn] of this.speedButtons) {
      btn.classList.toggle('active', !hud.paused && hud.speed === speed);
    }

    if (hud.selected) {
      this.selectedPanel.classList.remove('hidden');
      this.selTitle.textContent = hud.selected.title;
      this.selSub.textContent = hud.selected.subtitle;
      this.selDetail.textContent = hud.selected.detail;
    } else {
      this.selectedPanel.classList.add('hidden');
    }
  }
}
