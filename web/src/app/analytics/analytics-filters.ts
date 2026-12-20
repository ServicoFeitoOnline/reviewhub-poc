import { Injectable, computed, inject, linkedSignal } from '@angular/core';
import { Workspace } from '../core/workspace';

export const periods = [
  { days: 0, label: 'Todo o período' },
  { days: 1, label: 'Hoje' },
  { days: 7, label: 'Últimos 7 dias' },
  { days: 30, label: 'Últimos 30 dias' },
  { days: 90, label: 'Últimos 90 dias' },
];

export function periodStart(days: number, today = new Date()): number {
  if (!days) return Number.NEGATIVE_INFINITY;
  const start = new Date(today);
  start.setHours(0, 0, 0, 0);
  start.setDate(start.getDate() - days + 1);
  return start.getTime();
}

export const historyPageSize = 20;
export const historyDefaults = { query: '', kind: '', days: 0, limit: historyPageSize };
export const metricsDefaults = { platform: '', pipeline: '', days: 0, expandedProject: '' };

// Preserva a consulta durante a leitura de um PR. Trocar conta ou projeto inicia outra consulta.
@Injectable({ providedIn: 'root' })
export class AnalyticsFilters {
  private readonly workspace = inject(Workspace);
  private readonly scope = computed(() => [this.workspace.user().id, this.workspace.projectId()].join('/'));

  readonly history = linkedSignal({ source: this.scope, computation: () => historyDefaults });
  readonly metrics = linkedSignal({ source: this.scope, computation: () => metricsDefaults });
}
