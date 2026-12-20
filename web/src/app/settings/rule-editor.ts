import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  signal,
} from '@angular/core';
import type { Project, ProjectRule } from '../core/models';
import { errorMessage, Workspace } from '../core/workspace';
import { AppDialog } from '../shared/dialog';

@Component({
  selector: 'app-rule-editor',
  imports: [AppDialog],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-dialog
      title="Editar regra"
      confirmLabel="Salvar regra"
      icon="check"
      [busy]="busy()"
      [wide]="true"
      [error]="error()"
      [disabled]="!valid()"
      (dismiss)="dismiss.emit()"
      (confirm)="save()"
    >
      <div class="ref">
        <b>{{ rule().code }}</b> · {{ rule().title }}
        <small
          >{{ project().name }} · {{ rule().source }} · {{ rule().blocking ? 'Bloqueio' : 'Aviso' }}</small
        >
      </div>
      @if (rule().source === 'IA') {
        <label class="field">
          <span>Instrução de revisão</span>
          <textarea
            #text
            required
            [value]="description()"
            [maxLength]="descriptionLimit"
            [disabled]="busy()"
            (input)="description.set(text.value)"
          ></textarea>
        </label>
        <small class="counter">{{ description().length }} / {{ descriptionLimit }}</small>
      } @else {
        <p class="description">{{ rule().description }}</p>
      }
      <label class="choice">
        <input
          #toggle
          type="checkbox"
          [checked]="enabled()"
          [disabled]="busy() || lastActiveRule()"
          (change)="enabled.set(toggle.checked)"
        />
        Regra ativa
      </label>
      @if (lastActiveRule()) {
        <small>Ative outra regra de IA antes de desativar esta.</small>
      }
      <p class="description">A alteração vale para novas revisões e preserva as decisões anteriores.</p>
    </app-dialog>
  `,
  styles: `
    .field textarea {
      min-height: 150px;
    }
    .counter {
      display: block;
      text-align: right;
    }
    .choice {
      display: inline-flex;
      gap: 8px;
      align-items: center;
      font-size: 13px;
      font-weight: 600;
      margin: 14px 0 6px;
    }
    .choice input {
      accent-color: var(--brand);
      width: 17px;
      height: 17px;
      margin: 0;
    }
    .description {
      margin-top: 12px;
    }
    small {
      display: block;
    }
  `,
})
export class RuleEditor {
  private readonly workspace = inject(Workspace);

  readonly project = input.required<Project>();
  readonly rule = input.required<ProjectRule>();
  readonly dismiss = output<void>();

  protected readonly descriptionLimit = 1600;
  protected readonly description = linkedSignal(() => this.rule().description);
  protected readonly enabled = linkedSignal(() => this.rule().enabled);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly lastActiveRule = computed(() => {
    const rule = this.rule();
    return (
      rule.source === 'IA' &&
      rule.enabled &&
      !this.project().rules.some(
        (other) => other.code !== rule.code && other.source === 'IA' && other.enabled,
      )
    );
  });
  protected readonly valid = computed(
    () =>
      this.description().trim().length > 0 &&
      (this.enabled() !== this.rule().enabled || this.description().trim() !== this.rule().description),
  );

  protected async save(): Promise<void> {
    this.error.set('');
    this.busy.set(true);
    try {
      await this.workspace.saveRule(this.project(), {
        ...this.rule(),
        enabled: this.enabled(),
        description: this.description().trim(),
      });
      this.workspace.notify('Regra ' + this.rule().code + ' atualizada em ' + this.project().name + '.');
      this.dismiss.emit();
    } catch (error) {
      this.error.set(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
