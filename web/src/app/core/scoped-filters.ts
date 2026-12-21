import { computed, inject, signal } from '@angular/core';
import { Workspace } from './workspace';

// Cada conta mantém a própria consulta por projeto enquanto a aba estiver aberta.
export function scopedFilters<T>(initial: T) {
  const workspace = inject(Workspace);
  const values = signal<Record<string, T>>({});
  const scope = computed(() => [workspace.user().id, workspace.projectId()].join('/'));
  const current = computed(() => values()[scope()] ?? initial);

  function set(value: T): void {
    values.update((previous) => ({ ...previous, [scope()]: value }));
  }

  return { current, set };
}
