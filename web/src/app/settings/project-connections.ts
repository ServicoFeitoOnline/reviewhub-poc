import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import type { Connections, ConnectionTest } from '../core/models';
import { Workspace, errorMessage } from '../core/workspace';
import { Icon } from '../shared/icon';

@Component({
  selector: 'rh-project-connections',
  imports: [DatePipe, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="actions">
      <button type="button" class="btn secondary" [disabled]="busy()" (click)="test()">
        <rh-icon [name]="busy() ? 'loader-circle' : 'activity'" [class.spin]="busy()" [size]="16" />
        {{ busy() ? 'Testando conexões…' : report() ? 'Testar novamente' : 'Testar conexões' }}
      </button>
      @if (report(); as result) {
        <small>Teste de {{ result.at | date: 'dd/MM, HH:mm' }}</small>
      }
    </div>
    <div aria-live="polite" [attr.aria-busy]="busy()">
      @if (report(); as result) {
        @for (item of result.checks; track item.name) {
          <div class="result">
            <rh-icon [name]="item.ok ? 'circle-check' : 'circle-alert'" [class.ok]="item.ok" [size]="16" />
            <span
              ><strong>{{ item.name }}</strong> · {{ item.message }}</span
            >
          </div>
        }
      } @else {
        <div class="configuration">
          @for (item of connections; track item.key) {
            <span class="inline">
              <rh-icon [name]="configuration()[item.key] ? 'check' : 'clock-3'" [size]="15" />
              {{ item.title }} · {{ configuration()[item.key] ? 'Configurado' : 'Pendente' }}
            </span>
          }
        </div>
      }
    </div>
  `,
  styles: `
    :host {
      display: block;
      font-size: 12px;
    }
    .actions,
    .configuration {
      display: flex;
      align-items: center;
      flex-wrap: wrap;
      gap: 10px 16px;
    }
    .configuration {
      margin-top: 14px;
      color: var(--muted);
    }
    .result {
      display: flex;
      align-items: baseline;
      gap: 8px;
      margin-top: 10px;
    }
    .result rh-icon {
      color: #ac273e;
      align-self: flex-start;
      margin-top: 2px;
    }
    .result rh-icon.ok {
      color: #087351;
    }
  `,
})
export class ProjectConnections {
  private readonly workspace = inject(Workspace);
  readonly projectId = input.required<string>();
  readonly configuration = input.required<Connections>();
  protected readonly connections: { key: keyof Connections; title: string }[] = [
    { key: 'repository', title: 'Repositório' },
    { key: 'pipeline', title: 'Acesso da CI' },
    { key: 'ai', title: 'OpenAI' },
    { key: 'email', title: 'SMTP' },
  ];
  protected readonly busy = signal(false);
  protected readonly report = signal<{ at: Date; checks: ConnectionTest[] } | null>(null);

  protected async test(): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.report.set(null);
    try {
      const checks = await this.workspace.testConnections(this.projectId());
      this.report.set({ at: new Date(), checks });
    } catch (error) {
      this.workspace.notify(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
