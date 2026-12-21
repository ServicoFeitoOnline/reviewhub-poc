import { ChangeDetectionStrategy, Component, inject, OnInit, signal } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { errorMessage, Workspace } from './core/workspace';
import { Icon } from './shared/icon';
import { LoginPage } from './shell/login';
import { Navigation } from './shell/navigation';

@Component({
  selector: 'rh-app',
  imports: [Icon, LoginPage, Navigation, RouterOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (workspace.loading()) {
      <div class="startup" role="status">Abrindo o ReviewHub…</div>
    } @else if (workspace.loadError()) {
      <section class="startup" role="alert">
        <p>{{ workspace.loadError() }}</p>
        <button class="btn primary" (click)="workspace.start()">Tentar novamente</button>
      </section>
    } @else if (workspace.signedIn() && workspace.needsRefresh()) {
      <section class="startup" role="alert">
        <div class="card saved">
          <rh-icon name="circle-check" [size]="28" />
          <h2>Alteração salva</h2>
          <p>Não foi possível atualizar o painel. Recarregue os dados para continuar.</p>
          <button class="btn primary" [disabled]="refreshing()" (click)="retryRefresh()">
            <rh-icon name="refresh-cw" [size]="16" />
            {{ refreshing() ? 'Atualizando…' : 'Atualizar painel' }}
          </button>
        </div>
      </section>
    } @else if (workspace.signedIn()) {
      <rh-navigation />
      <div id="shell">
        <main><router-outlet /></main>
      </div>
    } @else {
      <rh-login />
    }
    <div id="toasts" role="status" aria-live="polite">
      @if (workspace.message()) {
        <div class="toast">{{ workspace.message() }}</div>
      }
    </div>
  `,
  styles: `
    .startup {
      display: grid;
      min-height: 90vh;
      place-content: center;
      justify-items: center;
      gap: 20px;
      padding: 20px;
      color: var(--brand);
    }
    .saved {
      max-width: 420px;
      padding: 30px;
      text-align: center;
    }
    .saved > rh-icon {
      color: #05845b;
      margin-bottom: 12px;
    }
    .saved p {
      margin: 12px 0 22px;
      color: var(--ink);
    }
  `,
})
export class App implements OnInit {
  protected readonly workspace = inject(Workspace);
  protected readonly refreshing = signal(false);

  ngOnInit(): void {
    void this.workspace.start();
  }

  protected async retryRefresh(): Promise<void> {
    this.refreshing.set(true);
    try {
      await this.workspace.refresh();
    } catch (error) {
      this.workspace.notify(errorMessage(error));
    } finally {
      this.refreshing.set(false);
    }
  }
}
