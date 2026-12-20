import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import type { ReviewEvent } from '../core/models';
import { Workspace } from '../core/workspace';
import { initials } from '../reviews/review-labels';
import { Icon } from '../shared/icon';
import {
  AnalyticsFilters,
  historyDefaults,
  historyPageSize,
  periods,
  periodStart,
} from './analytics-filters';

const events: Record<ReviewEvent['kind'], { label: string; icon: string }> = {
  review: { label: 'Revisões', icon: 'file-search' },
  commit: { label: 'Commits', icon: 'git-commit-horizontal' },
  exception: { label: 'Exceções', icon: 'shield-check' },
  warning: { label: 'Avisos ignorados', icon: 'triangle-alert' },
  approval: { label: 'Aprovações de PR', icon: 'circle-check' },
  email: { label: 'E-mails', icon: 'mail' },
};

function normalize(text: string): string {
  return text
    .normalize('NFD')
    .replace(/\p{Diacritic}/gu, '')
    .toLowerCase();
}

@Component({
  selector: 'app-history',
  imports: [DatePipe, FormsModule, Icon, RouterLink],
  templateUrl: './history.html',
  styleUrl: './history.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HistoryPage {
  private readonly workspace = inject(Workspace);
  protected readonly filters = inject(AnalyticsFilters).history;
  protected readonly categories = Object.entries(events);
  protected readonly periods = periods;
  protected readonly initials = initials;

  private readonly entries = computed(() => {
    const projects = new Map(this.workspace.projects().map((project) => [project.id, project.name]));
    return this.workspace
      .reviews()
      .flatMap((review) => {
        const project = projects.get(review.projectId) ?? review.projectId;
        const external = review.externalId ? '#' + review.externalId : '';
        const keywords = [review.title, '#' + review.id, external, project, review.authorName, review.branch];
        return review.history.map((event, index) => ({
          id: review.id + '-' + index,
          index,
          review,
          project,
          event,
          icon: events[event.kind].icon,
          time: Date.parse(event.at),
          terms: normalize([...keywords, event.actorName, event.text].join(' ')),
        }));
      })
      .sort((a, b) => b.time - a.time || b.review.id - a.review.id || b.index - a.index);
  });

  protected readonly matches = computed(() => {
    const { query, days, kind } = this.filters();
    const text = normalize(query.trim());
    const start = periodStart(days);
    return this.entries().filter(
      (row) => row.time >= start && (!kind || kind === row.event.kind) && (!text || row.terms.includes(text)),
    );
  });
  protected readonly rows = computed(() => this.matches().slice(0, this.filters().limit));
  protected readonly filtered = computed(() => {
    const { query, days, kind } = this.filters();
    return Boolean(query || days || kind);
  });

  protected filter(change: Partial<typeof historyDefaults>): void {
    this.filters.update((current) => ({ ...current, ...change, limit: historyPageSize }));
  }

  protected clear(): void {
    this.filters.set(historyDefaults);
  }

  protected more(): void {
    this.filters.update((current) => ({ ...current, limit: current.limit + historyPageSize }));
  }
}
