import { ChangeDetectionStrategy, Component, computed, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Workspace, errorMessage } from '../core/workspace';
import { Icon } from '../shared/icon';
import { CamposSenha } from './campos-senha';

@Component({
  selector: 'rh-login',
  imports: [FormsModule, Icon, CamposSenha],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login.html',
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
    .instrucao {
      margin-top: 10px;
      font-size: 13px;
      color: var(--muted);
    }
    .alternar {
      display: block;
      margin: 18px auto 0;
      color: var(--brand);
      font-size: 13px;
      font-weight: 500;
    }
    .alternar:hover {
      text-decoration: underline;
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
  private readonly campos = viewChild(CamposSenha);
  protected readonly workspace = inject(Workspace);
  protected readonly recuperar = signal(false);
  protected readonly mensagem = signal('');
  protected readonly erro = signal('');
  protected readonly aguardando = signal(false);
  protected email = '';
  protected senha = '';
  protected readonly rotuloAcao = computed(() => {
    const link = this.workspace.linkSenha();
    if (link) return link.convite ? 'Criar senha' : 'Salvar nova senha';
    return 'Entrar';
  });

  protected alternarFormulario(): void {
    const exibirRecuperacao = !this.recuperar() && !this.workspace.linkSenha();
    this.workspace.linkSenha.set(null);
    this.recuperar.set(exibirRecuperacao);
    this.erro.set('');
    this.mensagem.set('');
    this.senha = '';
  }

  protected async continuar(idLocal?: string): Promise<void> {
    if (this.aguardando() || this.recuperar()) return;

    this.aguardando.set(true);
    this.erro.set('');
    this.mensagem.set('');
    try {
      const link = this.workspace.linkSenha();
      if (link) {
        const senha = this.campos()!.validar();
        await this.workspace.definirSenha(link.codigo, senha);
        this.mensagem.set('Senha salva. Entre com seu e-mail e a nova senha.');
      } else {
        const dados = idLocal ? { localId: idLocal } : { email: this.email, password: this.senha };
        await this.workspace.login(dados);
      }
    } catch (erro) {
      this.erro.set(errorMessage(erro));
    } finally {
      this.aguardando.set(false);
    }
  }
}
