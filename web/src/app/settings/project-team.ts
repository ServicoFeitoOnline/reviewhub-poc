import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import type { Account, Project } from '../core/models';
import { Workspace } from '../core/workspace';
import { initials } from '../reviews/review-labels';
import { Icon } from '../shared/icon';
import { AccountEditor } from './account-editor';
import { roles } from './roles';

@Component({
  selector: 'rh-project-team',
  imports: [AccountEditor, Icon],
  templateUrl: './project-team.html',
  styleUrl: './project-team.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectTeam {
  private readonly workspace = inject(Workspace);
  readonly project = input.required<Project>();
  protected readonly usuario = this.workspace.user;
  protected readonly iniciais = initials;
  protected readonly editor = signal<{ conta: Account | null } | null>(null);

  protected readonly equipe = computed(() => {
    const projeto = this.project();
    const membros = this.workspace.accounts().filter((conta) => this.pertenceAoProjeto(conta));

    return membros.map((conta) => {
      const perfil = conta.projectRoles[projeto.id] ?? conta.role;
      const identidade = projeto.platform === 'GitLab' ? conta.gitLab : conta.bitbucket;
      const podeAbrirPr = conta.active && perfil !== 'manager';
      const identidadePendente = podeAbrirPr && !identidade && !projeto.local && !!projeto.repository;
      return { conta, perfil: roles[perfil], identidade, identidadePendente };
    });
  });

  protected readonly disponiveis = computed(() => {
    if (!this.usuario().isOwner) return [];
    return this.workspace.accounts().filter((conta) => conta.active && !this.pertenceAoProjeto(conta));
  });

  protected vincular(id: string): void {
    const conta = this.disponiveis().find((opcao) => opcao.id === id);
    if (conta) this.editor.set({ conta });
  }

  private pertenceAoProjeto(conta: Account): boolean {
    return conta.allProjects || conta.projectIds.includes(this.project().id);
  }
}
