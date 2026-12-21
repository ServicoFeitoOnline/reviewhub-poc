import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import type { Finding, Review, ReviewAction } from '../core/models';
import { errorMessage, Workspace } from '../core/workspace';
import { AppDialog } from '../shared/dialog';
import { actions } from './review-labels';

export interface ReviewCommand {
  review: Review;
  action: ReviewAction;
  finding?: Finding;
}

@Component({
  selector: 'app-review-decision',
  imports: [AppDialog],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @let action = description();
    @let review = command().review;
    <app-dialog
      [title]="action.title"
      [icon]="action.icon"
      [confirmLabel]="action.confirm"
      [tone]="tone()"
      [busy]="busy()"
      [error]="error()"
      [disabled]="!valid()"
      (dismiss)="dismiss.emit()"
      (confirm)="save()"
    >
      <p class="intro">{{ action.description }}</p>
      <div class="ref">
        <b>PR #{{ review.externalId ?? review.id }}</b> · {{ command().finding?.title || review.title }}
        <small>{{ projectName() }} · {{ review.branch }} → {{ review.target }}</small>
        <small>Commit {{ review.sha }}</small>
      </div>
      @if (action.comment; as comment) {
        <label class="field">
          <span>{{ comment.label }}{{ comment.required ? ' (obrigatória)' : ' (opcional)' }}</span>
          <textarea
            #reasonField
            rows="4"
            [required]="comment.required"
            [placeholder]="comment.placeholder"
            [maxLength]="reasonLimit"
            [disabled]="busy()"
            (input)="reason.set(reasonField.value)"
          ></textarea>
        </label>
        <small class="counter">{{ reason().length }} / {{ reasonLimit }}</small>
      }
    </app-dialog>
  `,
  styles: `
    .counter {
      display: block;
      text-align: right;
    }
  `,
})
export class ReviewDecision {
  private readonly workspace = inject(Workspace);

  // A versão do PR é congelada na abertura. Um novo commit invalida esta decisão.
  readonly command = input.required<ReviewCommand>();
  readonly dismiss = output<void>();

  protected readonly reasonLimit = 500;
  protected readonly reason = signal('');
  private readonly serverError = signal('');
  private readonly outdated = computed(() => {
    const selected = this.command().review;
    const current = this.workspace.allReviews().find((item) => item.id === selected.id);
    return (
      !current || current.closed || current.version !== selected.version || current.sha !== selected.sha
    );
  });
  protected readonly error = computed(() =>
    this.outdated() && !this.busy()
      ? 'O PR mudou. Feche esta janela e confira a versão atual antes de decidir.'
      : this.serverError(),
  );
  protected readonly busy = signal(false);
  protected readonly projectName = computed(
    () => this.workspace.projects().find((project) => project.id === this.command().review.projectId)?.name,
  );
  protected readonly description = computed(() => actions[this.command().action]);
  protected readonly valid = computed(
    () => !this.outdated() && (!this.description().comment?.required || this.reason().trim().length > 0),
  );
  protected readonly tone = computed(() => {
    switch (this.command().action) {
      case 'accept':
        return 'positive';
      case 'reject':
        return 'destructive';
      default:
        return 'primary';
    }
  });

  protected async save(): Promise<void> {
    const { review, action, finding } = this.command();
    this.serverError.set('');
    this.busy.set(true);
    try {
      await this.workspace.act(review, action, finding?.id ?? null, this.reason().trim());
      const updated = this.workspace.allReviews().find((item) => item.id === review.id);
      const approved = !this.workspace.needsRefresh() && updated?.state === 'approved' && !updated.closed;
      const status = approved ? ' aprovado.' : ' atualizado.';
      this.workspace.notify('PR #' + (review.externalId ?? review.id) + status);
      this.dismiss.emit();
    } catch (error) {
      this.serverError.set(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
