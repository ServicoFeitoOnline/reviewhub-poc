import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Workspace, errorMessage } from '../core/workspace';
import { Icon } from '../shared/icon';

@Component({
  selector: 'rh-login',
  imports: [FormsModule, Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: ` <main class="login">
    <section class="card">
      <div class="login-brand"><img src="assets/brand.svg" alt="eLaw" />ReviewHub</div>
      <form (ngSubmit)="signIn()">
        <h1>Acessar o ReviewHub</h1>
        <label class="field"
          ><span>E-mail</span>
          <input type="email" required [(ngModel)]="email" name="email" autocomplete="username" />
        </label>
        <label class="field"
          ><span>Senha</span>
          <input
            required
            type="password"
            [(ngModel)]="password"
            name="password"
            autocomplete="current-password"
          />
        </label>
        @if (error()) {
          <p role="alert">{{ error() }}</p>
        }
        <button class="btn primary wide" type="submit" [disabled]="busy() || !email || !password">
          Entrar
        </button>
        @if (workspace.localAccounts().length) {
          <details>
            <summary>Contas neste dispositivo</summary>
            @for (person of workspace.localAccounts(); track person.id) {
              <button type="button" class="option" (click)="signIn(person.id)" [disabled]="busy()">
                <rh-icon name="user-round" /> {{ person.name }}
              </button>
            }
          </details>
        }
      </form>
    </section>
  </main>`,
  styles: `
    .login {
      min-height: 100dvh;
      display: grid;
      place-items: center;
    }
    section {
      width: min(100%, 420px);
      overflow: hidden;
    }
    .login-brand {
      display: flex;
      gap: 18px;
      align-items: center;
      background: var(--banner);
      color: white;
      padding: 24px 30px;
      font-weight: 600;
      font-size: 18px;
    }
    img {
      width: 80px;
    }
    form {
      padding: 30px;
    }
    h1 {
      font-size: 22px;
    }
    details {
      margin-top: 22px;
      font-size: 13px;
    }
    summary {
      cursor: pointer;
      padding: 8px 0;
      color: var(--brand);
    }
    [role='alert'] {
      color: #ac273e;
      margin-top: 16px;
      font-size: 13px;
    }
  `,
})
export class LoginPage {
  protected readonly workspace = inject(Workspace);
  protected email = '';
  protected password = '';
  protected readonly error = signal('');
  protected readonly busy = signal(false);

  protected async signIn(localId?: string): Promise<void> {
    this.busy.set(true);
    try {
      await this.workspace.login(localId ? { localId } : { email: this.email, password: this.password });
    } catch (error) {
      this.error.set(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
