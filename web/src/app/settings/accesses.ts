import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import type { Account } from '../core/models';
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
  protected readonly roles = roles;
  protected readonly roleList = Object.entries(roles);
  protected readonly initials = initials;
  protected readonly query = signal('');
  protected readonly editor = signal<{ account: Account | null } | null>(null);
  protected readonly members = computed(() => {
    const scope = this.workspace.projectId();
    const projects = this.workspace.projects().filter((project) => !scope || project.id === scope);
    const query = normalize(this.query());

    return this.workspace
      .accounts()
      .filter((account) => !scope || account.allProjects || account.projectIds.includes(scope))
      .map((account) => {
        const names = projects
          .filter((project) => account.allProjects || account.projectIds.includes(project.id))
          .map((project) => project.name);
        const access = account.allProjects && !scope ? 'Todos os projetos' : names.join(', ');
        return { account, access, own: account.id === this.user().id };
      })
      .filter(({ account, access }) => {
        const fields = [account.name, account.email, roles[account.role].label, access];
        return normalize(fields.join(' ')).includes(query);
      });
  });
}
