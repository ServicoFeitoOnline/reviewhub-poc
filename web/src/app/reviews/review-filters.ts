import { computed, inject, Injectable, linkedSignal } from '@angular/core';
import type { Project, Review, ReviewState } from '../core/models';
import { Workspace } from '../core/workspace';

export interface ReviewFilters {
  text: string;
  state: ReviewState | '';
  platform: string;
  pipeline: string;
  days: number;
  newestFirst: boolean;
  page: number;
}

export const defaultFilters: ReviewFilters = {
  text: '',
  state: '',
  platform: '',
  pipeline: '',
  days: 0,
  newestFirst: true,
  page: 1,
};

// O usuário pode abrir um PR e voltar para a mesma página e busca.
@Injectable({ providedIn: 'root' })
export class ReviewListState {
  private readonly workspace = inject(Workspace);
  private readonly scope = computed(() => [this.workspace.user().id, this.workspace.projectId()].join('/'));

  readonly reviews = linkedSignal({ source: this.scope, computation: () => defaultFilters });
  readonly exceptions = linkedSignal({ source: this.scope, computation: () => defaultFilters });
}

function normalize(value: string): string {
  return value
    .normalize('NFD')
    .replace(/\p{Diacritic}/gu, '')
    .toLowerCase();
}

export function filterReviews(
  reviews: Review[],
  projects: Map<string, Project>,
  filters: ReviewFilters,
  now: Date,
): Review[] {
  const start = new Date(now);
  start.setDate(start.getDate() - filters.days);
  const query = normalize(filters.text.trim());
  return reviews
    .filter((review) => {
      const project = projects.get(review.projectId);
      if (filters.state && review.state !== filters.state) return false;
      if (filters.platform && project?.platform !== filters.platform) return false;
      if (filters.pipeline && project?.pipeline !== filters.pipeline) return false;
      if (filters.days && Date.parse(review.updated) < start.getTime()) return false;
      if (!query) return true;

      const reference = review.externalId ? '#' + review.externalId : '';
      const terms = [
        '#' + review.id,
        reference,
        review.title,
        review.authorName,
        project?.name,
        review.branch,
        review.sha,
      ];
      return normalize(terms.join(' ')).includes(query);
    })
    .sort((first, second) => {
      const difference = Date.parse(first.updated) - Date.parse(second.updated) || first.id - second.id;
      return filters.newestFirst ? -difference : difference;
    });
}
