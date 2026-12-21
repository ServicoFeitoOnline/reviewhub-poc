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
import { FormsModule } from '@angular/forms';
import type { Account, AccountInput, ResultadoConvite, Role } from '../core/models';
import { errorMessage, Workspace } from '../core/workspace';
import { AppDialog } from '../shared/dialog';
import { Icon } from '../shared/icon';
import { roles } from './roles';

const limits = {
  text: 120,
  email: 254,
};

function initialAccess(account: Account | null, projectId: string): AccountInput {
  const projectRoles = { ...account?.projectRoles };
  if (projectId && !account?.allProjects && !projectRoles[projectId]) {
    projectRoles[projectId] = 'author';
  }

  return {
    name: account?.name ?? '',
    email: account?.email ?? '',
    role: account?.role ?? 'author',
    active: account?.active ?? true,
    allProjects: account?.allProjects ?? false,
    projectIds: Object.keys(projectRoles),
    projectRoles,
    gitLab: account?.gitLab ?? null,
    bitbucket: account?.bitbucket ?? null,
    stamp: account?.stamp ?? null,
  };
}

@Component({
  selector: 'app-account-editor',
  imports: [AppDialog, FormsModule, Icon],
  templateUrl: './account-editor.html',
  styleUrl: './account-editor.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountEditor {
  private readonly workspace = inject(Workspace);
  readonly account = input.required<Account | null>();
  readonly projectId = input<string>();
  readonly dismiss = output<void>();

  protected readonly limits = limits;
  protected readonly roles = Object.entries(roles);
  protected readonly projects = computed(() => {
    const projects = this.workspace.projects();
    const current = projects.find((project) => project.id === this.projectId());
    if (!current) return projects;

    return [current, ...projects.filter((project) => project !== current)];
  });
  protected readonly novoVinculo = computed(() => {
    const conta = this.account();
    const projetoId = this.projectId();
    return !!conta && !!projetoId && !conta.allProjects && !conta.projectIds.includes(projetoId);
  });
  protected readonly busy = signal(false);
  protected readonly acessoLocal = this.workspace.localAccounts;
  protected readonly emailBloqueado = computed(() => {
    const conta = this.account();
    return !!conta && !conta.local && !conta.invitationPending && !this.acessoLocal().length;
  });
  protected readonly linkLocal = signal('');
  protected readonly alterado = signal(false);
  protected readonly recuperacao = signal(false);
  protected readonly error = signal('');
  protected readonly draft = linkedSignal(() => {
    const conta = this.account();
    const projetoId = this.projectId() ?? (conta ? '' : this.workspace.projectId());
    return initialAccess(conta, projetoId);
  });
  protected readonly globalAdmin = computed(() => this.draft().role === 'admin' && this.draft().allProjects);

  protected patch(changes: Partial<AccountInput>): void {
    this.error.set('');
    this.alterado.set(true);
    this.draft.update((current) => ({ ...current, ...changes }));
  }

  protected toggleProject(id: string, checked: boolean): void {
    const projectRoles = { ...this.draft().projectRoles };
    if (checked) {
      projectRoles[id] = 'author';
    } else {
      delete projectRoles[id];
    }
    this.patch({ projectRoles, projectIds: Object.keys(projectRoles) });
  }

  protected definirPerfil(projetoId: string, perfil: Role): void {
    this.patch({ projectRoles: { ...this.draft().projectRoles, [projetoId]: perfil } });
  }

  protected alternarEscopo(todos: boolean): void {
    this.patch({ allProjects: todos, role: 'author' });
  }

  protected async save(): Promise<void> {
    const access = this.draft();
    const validation = this.validate(access);
    if (validation) {
      this.error.set(validation);
      return;
    }

    this.error.set('');
    this.busy.set(true);
    try {
      const resultado = await this.workspace.saveAccount(this.account()?.id ?? null, {
        ...access,
        name: access.name.trim(),
        email: access.email.trim(),
        projectIds: access.allProjects ? [] : access.projectIds,
        projectRoles: access.allProjects ? {} : access.projectRoles,
        role: access.allProjects ? access.role : access.projectRoles[access.projectIds[0]],
        gitLab: access.gitLab?.trim() || null,
        bitbucket: access.bitbucket?.trim() || null,
      });
      if (resultado) {
        this.mostrarResultado(resultado);
      } else {
        this.workspace.notify('Acesso atualizado.');
        this.dismiss.emit();
      }
    } catch (error) {
      this.error.set(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }

  private validate(access: AccountInput): string {
    if (!access.name.trim() || !access.email.trim()) return 'Informe o nome e o e-mail.';
    if (!access.allProjects && !access.projectIds.length) return 'Selecione ao menos um projeto.';

    const projetoId = this.projectId();
    const adicionando = !this.account() || this.novoVinculo();
    if (projetoId && adicionando && !access.allProjects && !access.projectIds.includes(projetoId)) {
      return 'Selecione o projeto atual para adicionar o usuário à equipe.';
    }

    return '';
  }

  protected async gerarLink(): Promise<void> {
    const conta = this.account();
    if (!conta || this.busy()) return;

    this.error.set('');
    this.busy.set(true);
    this.recuperacao.set(!conta.invitationPending);
    try {
      const resultado = conta.invitationPending
        ? await this.workspace.reenviarConvite(conta.id)
        : await this.workspace.gerarRecuperacaoLocal(conta.id);
      this.mostrarResultado(resultado);
    } catch (erro) {
      this.error.set(errorMessage(erro));
    } finally {
      this.busy.set(false);
    }
  }

  private mostrarResultado(resultado: ResultadoConvite): void {
    if (resultado.localLink) {
      this.linkLocal.set(new URL(resultado.localLink, location.origin).href);
      return;
    }

    this.workspace.notify('Convite pendente. O envio por e-mail aguarda implementação.');
    this.dismiss.emit();
  }

  protected async copiarLink(): Promise<void> {
    try {
      await navigator.clipboard.writeText(this.linkLocal());
      this.workspace.notify('Link copiado.');
      this.dismiss.emit();
    } catch {
      this.error.set('Selecione e copie o link manualmente.');
    }
  }
}
