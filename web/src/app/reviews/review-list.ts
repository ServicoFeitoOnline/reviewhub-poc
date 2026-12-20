import { DatePipe } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { interval, map } from 'rxjs';
import { Workspace } from '../core/workspace';
import { Icon } from '../shared/icon';
import { NewReview } from './new-review';
import { PlatformLogo } from './platform-logo';
import { defaultFilters, filterReviews, ReviewFilters, ReviewListState } from './review-filters';
import { initials, states } from './review-labels';
import { ReviewPagination } from './review-pagination';
import { ReviewSummary } from './review-summary';

const MINUTE_MS = 60_000;
const MINUTES_PER_HOUR = 60;
const HOURS_PER_DAY = 24;

@Component({
  selector: 'app-review-list',
  imports: [
    DatePipe,
    FormsModule,
    Icon,
    NewReview,
    PlatformLogo,
    ReviewPagination,
    ReviewSummary,
    RouterLink,
  ],
  templateUrl: './review-list.html',
  styleUrl: './review-list.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown)': 'focusSearch($event)' },
})
export class ReviewList {
  private readonly workspace = inject(Workspace);
  private readonly lists = inject(ReviewListState);
  private readonly search = viewChild.required<ElementRef<HTMLInputElement>>('search');

  protected readonly exceptions = inject(ActivatedRoute).snapshot.data['exceptions'] === true;
  protected readonly filters = this.exceptions ? this.lists.exceptions : this.lists.reviews;
  protected readonly states = states;
  protected readonly stateOptions = Object.entries(states);
  protected readonly initials = initials;
  protected readonly pageSize = 7;
  protected readonly periods = [
    { days: 1, label: 'Últimas 24 horas' },
    { days: 7, label: 'Últimos 7 dias' },
    { days: 30, label: 'Últimos 30 dias' },
  ];
  protected readonly now = toSignal(interval(MINUTE_MS).pipe(map(() => new Date())), {
    initialValue: new Date(),
  });
  protected readonly showMore = signal(false);
  protected readonly creating = signal(false);

  protected readonly projects = computed(
    () => new Map(this.workspace.projects().map((project) => [project.id, project])),
  );
  private readonly scope = computed(() =>
    this.workspace
      .projects()
      .filter((project) => !this.workspace.projectId() || project.id === this.workspace.projectId()),
  );
  protected readonly platforms = computed(() => [
    ...new Set(this.scope().map((project) => project.platform)),
  ]);
  protected readonly pipelines = computed(() => [
    ...new Set(this.scope().map((project) => project.pipeline)),
  ]);
  protected readonly canCreate = computed(
    () => !this.exceptions && this.workspace.canCreate() && this.scope().some((project) => project.local),
  );

  protected readonly reviews = computed(() =>
    this.workspace.reviews().filter((review) => !this.exceptions || review.hasRequest),
  );
  protected readonly advancedCount = computed(() => {
    const { platform, pipeline, days } = this.filters();
    return [platform, pipeline, days].filter(Boolean).length;
  });
  protected readonly filtered = computed(() =>
    filterReviews(this.reviews(), this.projects(), this.filters(), this.now()),
  );
  protected readonly page = computed(() => {
    const last = Math.max(1, Math.ceil(this.filtered().length / this.pageSize));
    return Math.min(this.filters().page, last);
  });
  protected readonly rows = computed(() => {
    const start = (this.page() - 1) * this.pageSize;
    return this.filtered().slice(start, start + this.pageSize);
  });

  protected changeFilters(changes: Partial<ReviewFilters>): void {
    this.filters.update((current) => ({ ...current, page: 1, ...changes }));
  }

  protected clearFilters(): void {
    this.filters.set(defaultFilters);
  }

  protected focusSearch(event: KeyboardEvent): void {
    if (event.key !== '/' || event.ctrlKey || event.metaKey || event.altKey || this.creating()) return;
    if (
      event.target instanceof Element &&
      event.target.closest('input, textarea, select, dialog, [contenteditable]')
    )
      return;
    event.preventDefault();
    this.search().nativeElement.focus();
  }

  protected relativeDate(timestamp: string): string {
    const minutes = Math.floor((this.now().getTime() - Date.parse(timestamp)) / MINUTE_MS);
    if (minutes < 1) return 'Agora';
    if (minutes < MINUTES_PER_HOUR) return 'Há ' + minutes + ' min';
    const hours = Math.floor(minutes / MINUTES_PER_HOUR);
    if (hours < HOURS_PER_DAY) return 'Há ' + hours + ' h';
    const days = Math.floor(hours / HOURS_PER_DAY);
    return days === 1 ? 'Há 1 dia' : 'Há ' + days + ' dias';
  }
}
