import type { BuildingCatalogEntry, HudSnapshot, ResourceBundleDto } from '../render/types';

function formatClock(day: number, timeOfDay: number, weather: string, tempC: number, bonusPct: number): string {
  const totalMinutes = Math.floor(timeOfDay * 24 * 60) % (24 * 60);
  const hh = String(Math.floor(totalMinutes / 60)).padStart(2, '0');
  const mm = String(totalMinutes % 60).padStart(2, '0');
  const market = bonusPct > 0 ? ` · +${bonusPct}% Prod` : '';
  return `Day ${day} · ${hh}:${mm} · ${weather} (${tempC.toFixed(1)}°C)${market}`;
}

export function formatResourceCost(cost: ResourceBundleDto): string {
  const parts: string[] = [];
  if (cost.wood > 0) parts.push(`${cost.wood}W`);
  if (cost.stone > 0) parts.push(`${cost.stone}S`);
  if (cost.food > 0) parts.push(`${cost.food}F`);
  if (cost.planks > 0) parts.push(`${cost.planks}P`);
  if (cost.cutStone > 0) parts.push(`${cost.cutStone}CS`);
  if (cost.rations > 0) parts.push(`${cost.rations}R`);
  return parts.join(' ');
}

function canAfford(hud: HudSnapshot, cost: ResourceBundleDto): boolean {
  return (
    hud.wood >= cost.wood &&
    hud.stone >= cost.stone &&
    hud.food >= cost.food &&
    hud.planks >= cost.planks &&
    hud.cutStone >= cost.cutStone &&
    hud.rations >= cost.rations
  );
}

export interface HudCallbacks {
  onTogglePause: () => void;
  onSetSpeed: (speed: number) => void;
  onNewSeed: () => void;
  onOpenSaves: () => void;
  onSelectBuildKind: (kind: number | null) => void;
  onUpgradeSelected: () => void;
  onDemolishSelected: () => void;
}

export class HudController {
  private readonly woodEl = document.getElementById('r-wood')!;
  private readonly stoneEl = document.getElementById('r-stone')!;
  private readonly foodEl = document.getElementById('r-food')!;
  private readonly planksEl = document.getElementById('r-planks')!;
  private readonly cutStoneEl = document.getElementById('r-cutstone')!;
  private readonly rationsEl = document.getElementById('r-rations')!;
  private readonly capEl = document.getElementById('r-cap')!;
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
  private readonly selActions = document.getElementById('sel-actions')!;
  private readonly upgradeBtn = document.getElementById('btn-upgrade') as HTMLButtonElement;
  private readonly demolishBtn = document.getElementById('btn-demolish') as HTMLButtonElement;
  private readonly upgradeCostEl = document.getElementById('sel-upgrade-cost')!;
  private readonly buildBar = document.getElementById('build-bar')!;
  private readonly buildHint = document.getElementById('build-hint')!;
  private readonly buildButtons = new Map<number, { el: HTMLButtonElement; entry: BuildingCatalogEntry }>();
  private activeBuildKind: number | null = null;

  constructor(catalog: readonly BuildingCatalogEntry[], callbacks: HudCallbacks) {
    this.pauseBtn.addEventListener('click', callbacks.onTogglePause);
    for (const [speed, btn] of this.speedButtons) {
      btn.addEventListener('click', () => callbacks.onSetSpeed(speed));
    }
    document.getElementById('btn-seed')?.addEventListener('click', callbacks.onNewSeed);
    document.getElementById('btn-saves')?.addEventListener('click', callbacks.onOpenSaves);
    this.upgradeBtn.addEventListener('click', callbacks.onUpgradeSelected);
    this.demolishBtn.addEventListener('click', callbacks.onDemolishSelected);

    this.renderBuildPalette(catalog, callbacks.onSelectBuildKind);
  }

  setActiveBuildKind(kind: number | null): void {
    this.activeBuildKind = kind;
    for (const [k, item] of this.buildButtons) {
      item.el.classList.toggle('active', k === kind);
    }
    if (kind === null) {
      this.buildHint.classList.add('hidden');
    }
  }

  setBuildHint(text: string | null): void {
    if (!text) {
      this.buildHint.classList.add('hidden');
      return;
    }
    this.buildHint.textContent = text;
    this.buildHint.classList.remove('hidden');
  }

  update(hud: HudSnapshot): void {
    this.woodEl.textContent = String(hud.wood);
    this.stoneEl.textContent = String(hud.stone);
    this.foodEl.textContent = String(hud.food);
    this.planksEl.textContent = String(hud.planks);
    this.cutStoneEl.textContent = String(hud.cutStone);
    this.rationsEl.textContent = String(hud.rations);
    this.capEl.textContent = String(hud.storageCap);
    this.popEl.textContent = `${hud.colonists}/${hud.populationCap}`;
    this.clockEl.textContent = formatClock(hud.day, hud.timeOfDay, hud.weather, hud.temperatureC, hud.marketBonusPct);
    this.pauseBtn.textContent = hud.paused ? 'Resume' : 'Pause';
    this.pauseBtn.classList.toggle('active', hud.paused);

    for (const [speed, btn] of this.speedButtons) {
      btn.classList.toggle('active', !hud.paused && hud.speed === speed);
    }

    for (const { el, entry } of this.buildButtons.values()) {
      const lv1Cost = entry.tiers[0]?.cost;
      el.classList.toggle('unaffordable', lv1Cost ? !canAfford(hud, lv1Cost) : false);
    }

    this.updateSelection(hud);
  }

  private renderBuildPalette(catalog: readonly BuildingCatalogEntry[], onSelect: (kind: number | null) => void): void {
    this.buildBar.innerHTML = '';
    catalog.forEach((entry, idx) => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'build-btn';
      btn.title = entry.summary;

      const nameSpan = document.createElement('span');
      nameSpan.className = 'build-name';
      nameSpan.textContent = `[${idx + 1}] ${entry.name}`;

      const costSpan = document.createElement('span');
      costSpan.className = 'build-cost';
      costSpan.textContent = entry.tiers[0] ? formatResourceCost(entry.tiers[0].cost) : '';

      btn.append(nameSpan, costSpan);
      btn.addEventListener('click', () => {
        onSelect(this.activeBuildKind === entry.kind ? null : entry.kind);
      });
      this.buildBar.append(btn);
      this.buildButtons.set(entry.kind, { el: btn, entry });
    });
  }

  private updateSelection(hud: HudSnapshot): void {
    if (!hud.selected) {
      this.selectedPanel.classList.add('hidden');
      this.selActions.classList.add('hidden');
      return;
    }

    const sel = hud.selected;
    this.selectedPanel.classList.remove('hidden');
    this.selTitle.textContent = sel.title;
    this.selSub.textContent = sel.subtitle;
    this.selDetail.textContent = sel.detail;

    if (sel.kind === 'Building') {
      this.selActions.classList.remove('hidden');
      this.upgradeBtn.disabled = !sel.canUpgrade;
      this.demolishBtn.disabled = !sel.canDemolish;
      this.upgradeBtn.textContent =
        sel.level && sel.maxLevel && sel.level >= sel.maxLevel ? 'Max Level' : `Upgrade to Lv ${(sel.level ?? 1) + 1}`;
      const costText = sel.upgradeCost ? `Upgrade cost: ${formatResourceCost(sel.upgradeCost)}` : '';
      const reasonText = sel.upgradeBlockedReason ? ` (${sel.upgradeBlockedReason})` : '';
      this.upgradeCostEl.textContent = `${costText}${reasonText}`.trim();
    } else {
      this.selActions.classList.add('hidden');
    }
  }
}
