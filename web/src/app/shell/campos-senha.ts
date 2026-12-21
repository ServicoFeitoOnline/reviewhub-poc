import { ChangeDetectionStrategy, Component } from '@angular/core';
import { FormsModule } from '@angular/forms';

const minimo = 12;
const maximo = 128;

@Component({
  selector: 'rh-campos-senha',
  imports: [FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <label class="field">
      <span>Nova senha</span>
      <input
        type="password"
        name="novaSenha"
        required
        autocomplete="new-password"
        [minlength]="minimo"
        [maxlength]="maximo"
        [(ngModel)]="senha"
      />
      <small>Use de {{ minimo }} a {{ maximo }} caracteres.</small>
    </label>
    <label class="field">
      <span>Confirmar nova senha</span>
      <input
        type="password"
        name="confirmacao"
        required
        autocomplete="new-password"
        [maxlength]="maximo"
        [(ngModel)]="confirmacao"
      />
    </label>
  `,
  styles: ':host { display: block; margin-top: 17px; }',
})
export class CamposSenha {
  protected readonly minimo = minimo;
  protected readonly maximo = maximo;
  protected senha = '';
  protected confirmacao = '';

  validar(): string {
    if (!this.senha.trim() || this.senha.length < minimo || this.senha.length > maximo) {
      throw new Error(`Use de ${minimo} a ${maximo} caracteres na senha.`);
    }
    if (this.senha !== this.confirmacao) {
      throw new Error('As senhas não coincidem.');
    }
    return this.senha;
  }
}
