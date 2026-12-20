import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { Icon } from '../shared/icon';

const MAX_VISIBLE_PAGES = 3;

@Component({
  selector: 'app-review-pagination',
  imports: [Icon],
  host: { class: 'paginator' },
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <span aria-live="polite">
      <strong>{{ (page() - 1) * size() + 1 }}–{{ end() }}</strong> de <strong>{{ total() }}</strong>
      {{ total() === 1 ? 'PR' : 'PRs' }}
    </span>
    @if (pages() > 1) {
      <div role="navigation" aria-label="Paginação de pull requests">
        <button
          class="pg"
          type="button"
          aria-label="Página anterior"
          [disabled]="page() === 1"
          (click)="selectPage.emit(page() - 1)"
        >
          <rh-icon name="chevron-left" [size]="16" />
        </button>
        @for (number of visiblePages(); track number) {
          <button
            class="pg"
            type="button"
            [class.here]="page() === number"
            [attr.aria-label]="'Página ' + number"
            [attr.aria-current]="page() === number ? 'page' : null"
            (click)="selectPage.emit(number)"
          >
            {{ number }}
          </button>
        }
        <button
          class="pg"
          type="button"
          aria-label="Próxima página"
          [disabled]="page() === pages()"
          (click)="selectPage.emit(page() + 1)"
        >
          <rh-icon name="chevron-right" [size]="16" />
        </button>
      </div>
    }
  `,
})
export class ReviewPagination {
  readonly total = input.required<number>();
  readonly size = input.required<number>();
  readonly page = input.required<number>();
  readonly selectPage = output<number>();

  protected readonly pages = computed(() => Math.ceil(this.total() / this.size()));
  protected readonly end = computed(() => Math.min(this.page() * this.size(), this.total()));
  protected readonly visiblePages = computed(() => {
    const count = Math.min(MAX_VISIBLE_PAGES, this.pages());
    const centered = this.page() - Math.floor(count / 2);
    const start = Math.max(1, Math.min(centered, this.pages() - count + 1));
    return Array.from({ length: count }, (_, offset) => start + offset);
  });
}
