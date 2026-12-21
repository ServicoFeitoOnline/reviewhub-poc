import { ChangeDetectionStrategy, Component, inject, output, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Workspace, errorMessage } from '../core/workspace';
import { AppDialog } from '../shared/dialog';
import { CamposSenha } from './campos-senha';

@Component({
  selector: 'rh-alterar-senha',
  imports: [AppDialog, CamposSenha, FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-dialog
      title="Alterar minha senha"
      confirmLabel="Alterar senha"
      icon="key-round"
      [busy]="salvando()"
      [error]="erro()"
      (confirm)="salvar()"
      (dismiss)="fechar.emit()"
    >
      <p class="intro">Após a alteração, entre novamente em todos os dispositivos.</p>
      <label class="field">
        <span>Senha atual</span>
        <input type="password" name="atual" autocomplete="current-password" required [(ngModel)]="atual" />
      </label>
      <rh-campos-senha />
    </app-dialog>
  `,
})
export class AlterarSenha {
  private readonly workspace = inject(Workspace);
  private readonly campos = viewChild.required(CamposSenha);
  readonly fechar = output<void>();
  protected readonly erro = signal('');
  protected readonly salvando = signal(false);
  protected atual = '';

  protected async salvar(): Promise<void> {
    this.salvando.set(true);
    this.erro.set('');
    try {
      const nova = this.campos().validar();
      await this.workspace.alterarSenha(this.atual, nova);
    } catch (erro) {
      this.erro.set(errorMessage(erro));
    } finally {
      this.salvando.set(false);
    }
  }
}
