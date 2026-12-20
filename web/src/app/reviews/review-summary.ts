import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { Review, ReviewState } from '../core/models';
import { Icon } from '../shared/icon';
import { states } from './review-labels';

type StatusFilter = ReviewState | '';
const WEEK_DAYS = 7;
const categories: StatusFilter[] = ['', 'approved', 'warning', 'blocked', 'pending'];

function dayLabel(date: Date): string {
  return date.toDateString();
}

function activityByDay(reviews: Review[], today: Date): number[] {
  const totals = new Map<string, number>();
  for (const review of reviews) {
    const day = dayLabel(new Date(review.updated));
    totals.set(day, (totals.get(day) ?? 0) + 1);
  }
  return Array.from({ length: WEEK_DAYS }, (_, index) => {
    const date = new Date(today);
    date.setDate(today.getDate() - (WEEK_DAYS - 1) + index);
    return totals.get(dayLabel(date)) ?? 0;
  });
}

@Component({
  selector: 'app-review-summary',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'stats' },
  template: `
    @for (card of cards(); track card.state) {
      <button
        type="button"
        class="card stat"
        [class]="card.state || 'total'"
        [class.selected]="card.state && selected() === card.state"
        [attr.aria-pressed]="selected() === card.state"
        [attr.aria-label]="card.title + ' · ' + card.count"
        [title]="card.title + ' · PRs atualizados por dia nos últimos 7 dias'"
        (click)="selectState.emit(card.state === selected() ? '' : card.state)"
      >
        <span class="stat-title">
          <span><rh-icon [name]="card.icon" [size]="18" /></span>
          {{ card.title }}
        </span>
        <strong>{{ card.count }}</strong>
        <svg class="spark" viewBox="0 0 102 42" aria-hidden="true">
          <defs>
            <linearGradient [id]="card.gradient" x1="0%" y1="0%" x2="0%" y2="100%">
              <stop offset="0%" stop-color="currentColor" stop-opacity=".24" />
              <stop offset="100%" stop-color="currentColor" stop-opacity="0" />
            </linearGradient>
          </defs>
          <polygon
            [attr.points]="'3,42 ' + card.points + ' 99,42'"
            [attr.fill]="'url(#' + card.gradient + ')'"
          />
          <polyline
            [attr.points]="card.points"
            stroke="currentColor"
            stroke-linejoin="round"
            stroke-linecap="round"
            stroke-width="2"
            fill="none"
          />
        </svg>
      </button>
    }
  `,
})
export class ReviewSummary {
  readonly reviews = input.required<Review[]>();
  readonly today = input.required<Date>();
  readonly selected = input.required<StatusFilter>();
  readonly selectState = output<StatusFilter>();

  protected readonly cards = computed(() =>
    categories.map((state) => {
      const rows = this.reviews().filter((review) => !state || review.state === state);
      const values = activityByDay(rows, this.today());
      const maximum = Math.max(1, ...values);
      const chart = { left: 3, bottom: 36, height: 30, width: 96 };
      const points = values.map((count, index) => {
        const x = chart.left + (index / (WEEK_DAYS - 1)) * chart.width;
        const y = chart.bottom - (count / maximum) * chart.height;
        return x + ',' + y;
      });

      return {
        state,
        title: state ? states[state].plural : 'Total de PRs',
        icon: state ? states[state].icon : 'git-pull-request',
        count: rows.length,
        gradient: 'activity-' + (state || 'total'),
        points: points.join(' '),
      };
    }),
  );
}
