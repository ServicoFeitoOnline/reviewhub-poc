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
import type { Account, AccountInput } from '../core/models';
import { errorMessage, Workspace } from '../core/workspace';
import { AppDialog } from '../shared/dialog';
import { Icon } from '../shared/icon';
import { roles } from './roles';

const limits = {
  text: 120,
  email: 254,
  passwordMin: 12,
  passwordMax: 128,
};

function initialAccess(account: Account | null, projectId: string): AccountInput {
  return {
    name: account?.name ?? '',
    email: account?.email ?? '',
    role: account?.role ?? 'author',
    active: account?.active ?? true,
    allProjects: account?.allProjects ?? false,
    projectIds: account?.projectIds ?? (projectId ? [projectId] : []),
    gitLab: account?.gitLab ?? null,
    bitbucket: account?.bitbucket ?? null,
    password: null,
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
  readonly dismiss = output<void>();

  protected readonly limits = limits;
  protected readonly roles = Object.entries(roles);
  protected readonly projects = this.workspace.projects;
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly draft = linkedSignal(() => initialAccess(this.account(), this.workspace.projectId()));
  protected readonly globalAdmin = computed(() => this.draft().role === 'admin' && this.draft().allProjects);

  protected patch(changes: Partial<AccountInput>): void {
    this.error.set('');
    this.draft.update((current) => ({ ...current, ...changes }));
  }

  protected toggleProject(id: string, checked: boolean): void {
    const current = this.draft().projectIds;
    const projectIds = checked ? [...current, id] : current.filter((item) => item !== id);
    this.patch({ projectIds });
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
      await this.workspace.saveAccount(this.account()?.id ?? null, {
        ...access,
        name: access.name.trim(),
        email: access.email.trim(),
        projectIds: access.allProjects ? [] : access.projectIds,
        password: access.password || null,
        gitLab: access.gitLab?.trim() || null,
        bitbucket: access.bitbucket?.trim() || null,
      });
      this.workspace.notify(this.account() ? 'Acesso atualizado.' : 'Usuário criado.');
      this.dismiss.emit();
    } catch (error) {
      this.error.set(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }

  private validate(access: AccountInput): string {
    if (!access.name.trim() || !access.email.trim()) return 'Informe o nome e o e-mail.';
    if (!access.allProjects && !access.projectIds.length) return 'Selecione ao menos um projeto.';

    const password = access.password ?? '';
    if (!this.account() || password.length > 0) {
      if (!password.trim() || password.length < limits.passwordMin || password.length > limits.passwordMax) {
        return 'Use uma senha de ' + limits.passwordMin + ' a ' + limits.passwordMax + ' caracteres.';
      }
    }
    return '';
  }
}
