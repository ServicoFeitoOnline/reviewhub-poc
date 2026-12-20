import { ChangeDetectionStrategy, Component, inject, OnInit } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Workspace } from './core/workspace';
import { LoginPage } from './shell/login';
import { Navigation } from './shell/navigation';

@Component({
  selector: 'rh-app',
  imports: [LoginPage, Navigation, RouterOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (workspace.loading()) {
      <div class="startup" role="status">Abrindo o ReviewHub…</div>
    } @else if (workspace.loadError()) {
      <section class="startup" role="alert">
        <p>{{ workspace.loadError() }}</p>
        <button class="btn primary" (click)="workspace.start()">Tentar novamente</button>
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
  styles:
    '.startup {display:grid;min-height:90vh;place-content:center;justify-items:center;gap:20px;color:var(--brand)}',
})
export class App implements OnInit {
  protected readonly workspace = inject(Workspace);
  ngOnInit(): void {
    void this.workspace.start();
  }
}
