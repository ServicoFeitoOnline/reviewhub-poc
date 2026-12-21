import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import type { Finding, ReviewAction } from '../core/models';
import { Icon } from '../shared/icon';
import { actions, awaitsManualReview, decisions, findingState, states } from './review-labels';

const resolutions = {
  requested: decisions.request,
  accepted: decisions.accept,
  rejected: decisions.reject,
  ignored: decisions.ignore,
  manual: decisions.manual,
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
    .code-line {
      display: grid;
      grid-template-columns: auto minmax(0, 1fr);
      align-items: baseline;
      margin: 0 0 15px;
      border-radius: 6px;
      background: #f8f6fa;
      border: 1px solid var(--line);
      border-left: 3px solid var(--accent);
      color: #41304a;
      font:
        13px / 1.6 ui-monospace,
        SFMono-Regular,
        Consolas,
        monospace;
    }
    .code-line span {
      color: var(--muted);
      padding: 10px 12px;
      user-select: none;
    }
    .code-line code {
      padding: 10px 14px;
      border-left: 1px solid var(--line);
      white-space: pre-wrap;
      overflow-wrap: anywhere;
      tab-size: 4;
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
  protected readonly manual = computed(() => this.finding().resolution === 'manual');
  protected readonly waiting = computed(() => awaitsManualReview(this.finding()));
  protected readonly state = computed(() => findingState(this.finding()));
  protected readonly icon = computed(() => {
    if (this.manual()) return 'user-round-check';
    if (this.waiting()) return 'user-round';
    return this.finding().source === 'CI' ? 'workflow' : 'file-search';
  });
  protected readonly label = computed(() => {
    const { resolution, level } = this.finding();
    if (resolution) return resolutions[resolution];
    if (this.waiting()) return 'Aguardando revisão humana';
    return level === 'approved' ? 'Sem pendências' : states[level].label;
  });
}
