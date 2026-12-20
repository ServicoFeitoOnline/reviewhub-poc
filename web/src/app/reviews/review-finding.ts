import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { Finding, ReviewAction, ReviewState } from '../core/models';
import { Icon } from '../shared/icon';
import { actions, states } from './review-labels';

const resolutions = {
  requested: 'Exceção solicitada',
  accepted: 'Exceção aprovada',
  rejected: 'Exceção recusada',
  ignored: 'Aviso ignorado',
};

@Component({
  selector: 'app-review-finding',
  imports: [Icon],
  templateUrl: './review-finding.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    .check-head h3,
    .filename {
      overflow-wrap: anywhere;
    }
    .check-head > div {
      min-width: 0;
    }
    .check-head .pill {
      margin-left: auto;
    }
    .comment p {
      white-space: pre-line;
    }
    .check-content p {
      overflow-wrap: anywhere;
    }
    .filename code {
      min-width: 0;
      overflow-wrap: anywhere;
    }
    @media (max-width: 520px) {
      .check-head .pill {
        margin-left: 0;
      }
      .filename {
        flex-wrap: wrap;
      }
    }
  `,
})
export class ReviewFinding {
  readonly finding = input.required<Finding>();
  readonly author = input.required<string>();
  readonly decide = output<ReviewAction>();

  protected readonly actions = actions;
  protected readonly state = computed<ReviewState>(() => {
    const { resolution, level } = this.finding();
    return resolution === 'accepted' || resolution === 'ignored' ? 'approved' : level;
  });
  protected readonly label = computed(() => {
    const { resolution, level } = this.finding();
    if (resolution) return resolutions[resolution];
    return level === 'approved' ? 'Sem pendências' : states[level].label;
  });
}
