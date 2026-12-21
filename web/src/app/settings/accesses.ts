import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import type { Account, Project } from '../core/models';
import { Workspace } from '../core/workspace';
import { initials } from '../reviews/review-labels';
import { Icon } from '../shared/icon';
import { AccountEditor } from './account-editor';
import { roles } from './roles';

function normalize(value: string): string {
  return value
    .normalize('NFD')
    .replace(/\p{Diacritic}/gu, '')
    .toLowerCase()
    .trim();
}

function resumirAcesso(conta: Account, projetos: Project[], escopo: string) {
  const vinculados = projetos.filter((projeto) => conta.allProjects || conta.projectIds.includes(projeto.id));
  const perfil = escopo ? conta.projectRoles[escopo] ?? conta.role : conta.role;
  const perfisDistintos = vinculados.some((projeto) => conta.projectRoles[projeto.id] !== perfil);

  if (perfisDistintos) {
    const access = vinculados.map((projeto) => {
      const papel = conta.projectRoles[projeto.id];
      return projeto.name + ' · ' + roles[papel].label;
    });
    return { access, permission: { icon: 'layers', label: 'Por projeto' } };
  }

  const todos = conta.allProjects && !escopo;
  const nomes = vinculados.map((projeto) => projeto.name);
  const access = todos ? ['Todos os projetos'] : nomes;
  return { access, permission: roles[perfil] };
}

@Component({
  selector: 'app-access-page',
  imports: [AccountEditor, Icon],
  templateUrl: './accesses.html',
  styleUrl: './accesses.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'ins-page' },
})
export class AccessPage {
  private readonly workspace = inject(Workspace);
  protected readonly user = this.workspace.user;
  protected readonly perfilEmExibicao = this.workspace.perfilEmExibicao;
  protected readonly roleList = Object.entries(roles);
  protected readonly initials = initials;
  protected readonly query = signal('');
  protected readonly editor = signal<{ account: Account | null } | null>(null);
  protected readonly members = computed(() => {
    const scope = this.workspace.projectId();
    const projects = this.workspace.projects().filter((project) => !scope || project.id === scope);
    const query = this.perfilEmExibicao() === 'author' ? '' : normalize(this.query());

    return this.workspace
      .accounts()
      .filter((account) => !scope || account.allProjects || account.projectIds.includes(scope))
      .map((account) => {
        const resumo = resumirAcesso(account, projects, scope);
        return { account, ...resumo, own: account.id === this.user().id };
      })
      .filter(({ account, access, permission }) => {
        const fields = [account.name, account.email, permission.label, ...access];
        return normalize(fields.join(' ')).includes(query);
      });
  });
}
