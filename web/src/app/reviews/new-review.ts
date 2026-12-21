import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  linkedSignal,
  output,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import type { ReviewBranch } from '../core/models';
import { errorMessage, Workspace } from '../core/workspace';
import { AppDialog } from '../shared/dialog';
import { Icon } from '../shared/icon';
import { PlatformLogo } from './platform-logo';
import { initials } from './review-labels';

@Component({
  selector: 'app-new-review',
  imports: [FormsModule, Icon, PlatformLogo, AppDialog],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-dialog
      title="Nova revisão"
      confirmLabel="Iniciar revisão"
      icon="file-search"
      [wide]="true"
      [busy]="busy()"
      [error]="error()"
      [disabled]="!valid()"
      (dismiss)="dismiss.emit()"
      (confirm)="create()"
    >
      <label class="field">
        <span>Projeto</span>
        <span class="select">
          <select
            name="project"
            [ngModel]="projectId()"
            (ngModelChange)="projectId.set($event)"
            [disabled]="busy()"
          >
            @for (item of projects(); track item.id) {
              <option [value]="item.id">{{ item.name }}</option>
            }
          </select>
          <rh-icon name="chevron-down" [size]="16" />
        </span>
      </label>
      @if (selectedBranch(); as selection) {
        <label class="field">
          <span>Branch de origem</span>
          <span class="select">
            <select
              name="branch"
              id="branch"
              [ngModel]="branch()"
              (ngModelChange)="branch.set($event)"
              [disabled]="busy()"
            >
              @for (item of branches(); track item.branch) {
                <option [value]="item.branch">{{ item.branch }}</option>
              }
            </select>
            <rh-icon name="chevron-down" [size]="16" />
          </span>
        </label>
        <div class="branch-info">
          @if (project(); as repository) {
            <span class="inline">
              <app-platform-logo [platform]="repository.platform" />{{ repository.platform }}
            </span>
          }
          <span class="inline"><rh-icon name="git-merge" [size]="16" /> Destino <code>main</code></span>
          <span class="inline">
            <span [class]="'avatar small a-' + selection.authorId">{{
              initials(selection.authorName)
            }}</span>
            {{ selection.authorName }}
          </span>
        </div>
        <label class="field">
          <span>Título do PR</span>
          <input
            type="text"
            name="title"
            required
            [maxLength]="titleLimit"
            [disabled]="busy()"
            [ngModel]="title()"
            (ngModelChange)="title.set($event)"
          />
        </label>
      } @else {
        <p class="note">Não há branches disponíveis para revisão neste projeto.</p>
      }
    </app-dialog>
  `,
  styles: `
    app-platform-logo {
      font-size: 17px;
    }
    select {
      min-width: 0;
      text-overflow: ellipsis;
    }
  `,
})
export class NewReview {
  private readonly workspace = inject(Workspace);
  private readonly router = inject(Router);
  readonly dismiss = output<void>();

  protected readonly initials = initials;
  protected readonly titleLimit = 120;
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly projects = computed(() =>
    this.workspace.projects().filter((project) => project.local),
  );
  protected readonly projectId = signal(this.workspace.projectId() || this.projects()[0]?.id || '');
  protected readonly project = computed(() => this.projects().find((item) => item.id === this.projectId()));
  protected readonly branches = computed(() => {
    const authors = this.workspace
      .accounts()
      .filter(
        (account) =>
          account.active && (account.allProjects || account.projectIds.includes(this.projectId())),
      );
    const allowed = new Set(authors.map((author) => author.id));
    return this.workspace.branches().filter((item) => allowed.has(item.authorId));
  });
  protected readonly branch = linkedSignal<ReviewBranch[], string>({
    source: this.branches,
    computation: (branches, previous) => {
      const selected = branches.find((item) => item.branch === previous?.value);
      return selected?.branch ?? branches[0]?.branch ?? '';
    },
  });
  protected readonly selectedBranch = computed(() =>
    this.branches().find((item) => item.branch === this.branch()),
  );
  private readonly defaultTitle = computed(() => this.selectedBranch()?.title ?? '');
  protected readonly title = linkedSignal(this.defaultTitle);
  protected readonly valid = computed(
    () => !!this.project() && !!this.selectedBranch() && this.title().trim().length > 0,
  );

  protected async create(): Promise<void> {
    this.error.set('');
    this.busy.set(true);
    try {
      const review = await this.workspace.create({
        projectId: this.projectId(),
        branch: this.branch(),
        title: this.title().trim(),
      });
      if (this.workspace.projectId()) this.workspace.projectId.set(this.projectId());
      this.workspace.notify('Revisão criada para o PR #' + review.id + '.');
      this.dismiss.emit();
      await this.router.navigate(['/pull-requests', review.id]);
    } catch (error) {
      this.error.set(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
