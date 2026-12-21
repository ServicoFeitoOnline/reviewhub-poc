import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input, linkedSignal, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Project, ProjectInput } from '../core/models';
import { Workspace, errorMessage } from '../core/workspace';
import { AppDialog } from '../shared/dialog';
import { Icon } from '../shared/icon';

@Component({
  selector: 'rh-project-editor',
  imports: [FormsModule, NgTemplateOutlet, AppDialog, Icon],
  templateUrl: './project-editor.html',
  styleUrl: './project-editor.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectEditor {
  protected readonly workspace = inject(Workspace);
  private readonly router = inject(Router);
  readonly project = input.required<Project | null>();
  readonly modelo = input<Project | null>(null);
  readonly embedded = input(false);
  readonly dismiss = output<void>();
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  // A atualização periódica do painel não deve apagar uma edição em andamento.
  protected readonly draft = linkedSignal<Project | null, ProjectInput>({
    source: this.project,
    computation: (projeto, anterior) => {
      if (anterior && anterior.source?.id === projeto?.id && anterior.source?.version === projeto?.version) {
        return anterior.value;
      }

      const modelo = this.modelo();
      return {
        id: projeto?.id ?? '',
        name: projeto?.name ?? modelo?.name ?? '',
        platform: projeto?.platform ?? modelo?.platform ?? 'GitLab',
        repository: projeto?.repository ?? '',
        pipeline: projeto?.pipeline ?? modelo?.pipeline ?? '',
        tech: projeto?.tech ?? modelo?.tech ?? '',
        leadEmail: projeto?.leadEmail ?? '',
        version: projeto?.version ?? null,
        monitoring: projeto?.repository ? projeto.monitoring : true,
        commentOnGitLab: projeto?.commentOnGitLab ?? false,
        approveOnGitLab: projeto?.approveOnGitLab ?? false,
      };
    },
  });

  protected async salvar(): Promise<void> {
    if (this.busy() || !this.workspace.user().isOwner) return;

    const dados = this.draft();
    const novo = !this.project();
    const vinculado = !this.project()?.local && !!dados.repository.trim();
    const gitLab = vinculado && dados.platform === 'GitLab';

    this.busy.set(true);
    this.error.set('');
    try {
      await this.workspace.saveProject({
        ...dados,
        monitoring: vinculado && dados.monitoring,
        commentOnGitLab: gitLab && dados.commentOnGitLab,
        approveOnGitLab: gitLab && dados.approveOnGitLab,
      });
      this.workspace.notify('Projeto salvo.');
      this.dismiss.emit();
      if (novo) {
        this.workspace.projectId.set(dados.id.trim());
        await this.router.navigate(['/projetos', dados.id.trim(), 'configuracao']);
      }
    } catch (erro) {
      this.error.set(errorMessage(erro));
    } finally {
      this.busy.set(false);
    }
  }
}
