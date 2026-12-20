import {
  ChangeDetectionStrategy,
  Component,
  inject,
  input,
  linkedSignal,
  output,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Workspace, errorMessage } from '../core/workspace';
import { Project, ProjectInput } from '../core/models';
import { AppDialog } from '../shared/dialog';
import { Icon } from '../shared/icon';

@Component({
  selector: 'rh-project-editor',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, AppDialog, Icon],
  template: `
    <app-dialog
      [title]="project() ? 'Editar projeto' : 'Novo projeto'"
      icon="check"
      [busy]="busy()"
      [wide]="true"
      [error]="error()"
      confirmLabel="Salvar projeto"
      (confirm)="save()"
      (dismiss)="dismiss.emit()"
    >
      <div class="form-grid">
        <label class="field">
          <span>Nome do projeto</span>
          <input
            required
            maxlength="120"
            name="name"
            [(ngModel)]="draft().name"
            placeholder="Portal do Cliente"
          />
        </label>
        <label class="field">
          <span>Identificador</span>
          <input
            required
            maxlength="40"
            name="id"
            pattern="[a-z][a-z0-9\\-]{1,39}"
            placeholder="portal-cliente"
            [disabled]="!!project()"
            [(ngModel)]="draft().id"
          />
        </label>
        <label class="field">
          <span>Plataforma</span>
          <span class="select"
            ><select name="platform" [disabled]="!!project()" [(ngModel)]="draft().platform">
              <option>GitLab</option>
              <option>Bitbucket</option></select
            ><rh-icon name="chevron-down" [size]="16"
          /></span>
        </label>
        <label class="field">
          <span>Repositório</span>
          <input
            required
            maxlength="120"
            name="repository"
            [disabled]="!!project()"
            [(ngModel)]="draft().repository"
            placeholder="equipe/projeto"
          />
        </label>
        <label class="field">
          <span>Pipeline</span>
          <input
            required
            maxlength="120"
            name="pipeline"
            [(ngModel)]="draft().pipeline"
            placeholder="GitLab CI"
          />
        </label>
        <label class="field">
          <span>Tecnologia</span>
          <input required maxlength="120" name="tech" [(ngModel)]="draft().tech" placeholder="C# / .NET" />
        </label>
      </div>
      <label class="field">
        <span>E-mail do responsável técnico</span>
        <input required type="email" name="lead" maxlength="254" [(ngModel)]="draft().leadEmail" />
      </label>
      @if (!project()) {
        <small class="note"
          ><rh-icon name="info" [size]="15" />Após o cadastro, configure as credenciais no servidor e os
          webhooks na plataforma.</small
        >
      }
    </app-dialog>
  `,
  styles: `
    .form-grid {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 14px;
    }
    .form-grid .field {
      margin: 0;
      min-width: 0;
    }
    @media (max-width: 500px) {
      .form-grid {
        grid-template-columns: 1fr;
      }
    }
  `,
})
export class ProjectEditor {
  private readonly workspace = inject(Workspace);
  readonly project = input.required<Project | null>();
  readonly dismiss = output<void>();
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly draft = linkedSignal<ProjectInput>(() => {
    const project = this.project();
    return {
      id: project?.id ?? '',
      name: project?.name ?? '',
      platform: project?.platform ?? 'GitLab',
      repository: project?.repository ?? '',
      pipeline: project?.pipeline ?? '',
      tech: project?.tech ?? '',
      leadEmail: project?.leadEmail ?? '',
      version: project?.version ?? null,
    };
  });

  protected async save(): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    try {
      await this.workspace.saveProject(this.draft());
      if (!this.project()) this.workspace.projectId.set(this.draft().id);
      this.workspace.notify('Projeto salvo.');
      this.dismiss.emit();
    } catch (error) {
      this.error.set(errorMessage(error));
    } finally {
      this.busy.set(false);
    }
  }
}
