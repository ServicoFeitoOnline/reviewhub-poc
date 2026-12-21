import { ChangeDetectionStrategy, Component, inject, input, signal } from '@angular/core';
import type { Project } from '../core/models';
import { Workspace } from '../core/workspace';
import { Icon } from '../shared/icon';
import { ProjectEditor } from './project-editor';

@Component({
  selector: 'rh-project-connections',
  imports: [Icon, ProjectEditor],
  templateUrl: './project-connections.html',
  styleUrl: './project-connections.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectConnections {
  protected readonly workspace = inject(Workspace);
  readonly project = input.required<Project>();
  readonly detalhado = input(false);
  protected readonly editar = signal(false);
  protected readonly conexoes = [
    { nome: 'Eventos do repositório', descricao: 'Receber abertura e atualização de PRs por webhook.', icone: 'git-branch' },
    { nome: 'Pipeline', descricao: 'Consultar compilação e testes do commit.', icone: 'workflow' },
    { nome: 'OpenAI', descricao: 'Revisar o código conforme as regras do projeto.', icone: 'file-search' },
    { nome: 'E-mail', descricao: 'Enviar convites e alertas ao responsável técnico.', icone: 'mail' },
  ] as const;
}
